using JobRadar.Core.Fetching;
using JobRadar.Core.Processing;
using JobRadar.Core.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace JobRadar.Core.Tests;

public class FetchCoordinatorTests
{
    private static readonly JobSearch Search = new([".NET"], new DateOnly(2026, 12, 12), 5);

    private readonly InMemoryJobRepository _repo = new();
    private readonly RecordingJobQueue _queue = new();

    private FetchCoordinator Coordinator(params IJobSource[] sources) =>
        new(sources, _repo, _queue, NullLogger<FetchCoordinator>.Instance);

    [Fact]
    public async Task RunAsync_enqueues_only_unknown_jobs()
    {
        var known = new JobPosting("ba", "1", ".NET", "ACME", "Berlin", CountryCodes.Germany, false, null, null, new Uri("https://example.com/1"));
        await _repo.AddAsync(new NewJob(known, "fp", new MatchResult(false, 0, []), false, new HashSet<string>(), null, DateTimeOffset.UnixEpoch), CancellationToken.None);

        var results = await Coordinator(new FakeJobSource("ba", ["1", "2", "3"])).RunAsync(Search, CancellationToken.None);

        Assert.Equal([new SourceRunResult("ba", 3, 2, null)], results);
        Assert.Equal(["2", "3"], _queue.Enqueued.Select(j => j.SourceId));
    }

    [Fact]
    public async Task RunAsync_dedupes_within_one_run()
    {
        var results = await Coordinator(new FakeJobSource("ba", ["2", "2"])).RunAsync(Search, CancellationToken.None);

        Assert.Equal([new SourceRunResult("ba", 2, 1, null)], results);
        Assert.Single(_queue.Enqueued);
    }

    [Fact]
    public async Task RunAsync_OneSourceThrows_OtherStillEnqueued()
    {
        var failing = new FakeJobSource("a", ["1"], new HttpRequestException("boom"));
        var healthy = new FakeJobSource("b", ["1", "2"]);

        var results = await Coordinator(failing, healthy).RunAsync(Search, CancellationToken.None);

        Assert.Equal(2, results.Count);
        Assert.Equal("a", results[0].Source);
        Assert.Equal(1, results[0].Enqueued);
        Assert.NotNull(results[0].Error);
        Assert.Contains("boom", results[0].Error);
        Assert.Equal(new SourceRunResult("b", 2, 2, null), results[1]);
        Assert.Equal(3, _queue.Enqueued.Count);
    }

    [Fact]
    public async Task RunAsync_cancellation_is_not_swallowed()
    {
        using var stop = new CancellationTokenSource();
        await stop.CancelAsync();
        var cancelled = new FakeJobSource("a", ["1"], new OperationCanceledException());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Coordinator(cancelled).RunAsync(Search, stop.Token));
    }

    [Fact]
    public async Task RunAsync_a_timeout_in_one_source_does_not_stop_the_others()
    {
        var results = await Coordinator(new FakeJobSource("a", [], new TaskCanceledException("timeout")), new FakeJobSource("b", ["1"])).RunAsync(Search, CancellationToken.None);

        Assert.Equal("timeout", results[0].Error);
        Assert.Equal("b", Assert.Single(_queue.Enqueued).Source);
    }
}
