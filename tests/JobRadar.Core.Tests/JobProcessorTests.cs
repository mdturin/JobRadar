using JobRadar.Core.Processing;
using JobRadar.Core.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace JobRadar.Core.Tests;

public class JobProcessorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 5, 0, 0, TimeSpan.Zero);

    private readonly InMemoryJobRepository _repo = new();
    private readonly RecordingAlertSender _alerts = new();
    private readonly JobProcessor _processor;

    public JobProcessorTests()
    {
        var scorer = new JobScorer(new FilterOptions { Must = [".NET"], Threshold = 50 });
        _processor = new JobProcessor(_repo, _alerts, scorer, new FakeTimeProvider(Now));
    }

    private static JobPosting Job(string source = "ba", string id = "1", string title = "Senior .NET Developer (m/w/d)", string company = "ACME GmbH") =>
        new(source, id, title, company, "Berlin", false, null, new DateOnly(2026, 12, 12), new Uri($"https://example.com/{source}/{id}"));

    [Fact]
    public async Task New_match_is_stored_then_alerted_once()
    {
        var outcome = await _processor.ProcessAsync(Job(), CancellationToken.None);

        Assert.Equal(ProcessOutcome.StoredAndAlerted, outcome);
        var alert = Assert.Single(_alerts.Sent);
        Assert.Equal("Senior .NET Developer (m/w/d)", alert.Title);
        Assert.Equal("ACME GmbH", alert.Company);
        Assert.Equal(50, alert.Score);
        Assert.Equal(new Uri("https://example.com/ba/1"), alert.Url);
        Assert.Equal(Now, Assert.Single(_repo.Rows).AlertedAt);
    }

    [Fact]
    public async Task New_non_match_is_stored_without_alert()
    {
        var outcome = await _processor.ProcessAsync(Job(title: "Java Developer"), CancellationToken.None);

        Assert.Equal(ProcessOutcome.Stored, outcome);
        Assert.Empty(_alerts.Sent);
        var row = Assert.Single(_repo.Rows);
        Assert.False(row.IsMatch);
        Assert.Null(row.AlertedAt);
    }

    [Fact]
    public async Task Same_job_twice_alerts_once()
    {
        await _processor.ProcessAsync(Job(), CancellationToken.None);
        var second = await _processor.ProcessAsync(Job(), CancellationToken.None);

        Assert.Equal(ProcessOutcome.AlreadySeen, second);
        Assert.Single(_alerts.Sent);
        Assert.Single(_repo.Rows);
    }

    [Fact]
    public async Task Alert_failure_then_retry_alerts_without_new_row()
    {
        _alerts.Fail = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => _processor.ProcessAsync(Job(), CancellationToken.None));
        Assert.Null(Assert.Single(_repo.Rows).AlertedAt);

        _alerts.Fail = false;
        var retry = await _processor.ProcessAsync(Job(), CancellationToken.None);

        Assert.Equal(ProcessOutcome.AlertRetried, retry);
        Assert.Single(_alerts.Sent);
        Assert.Equal(Now, Assert.Single(_repo.Rows).AlertedAt);
    }

    [Fact]
    public async Task Same_fingerprint_from_other_source_is_duplicate_without_alert()
    {
        await _processor.ProcessAsync(Job(source: "ba", id: "1"), CancellationToken.None);

        var outcome = await _processor.ProcessAsync(Job(source: "arbeitnow", id: "x", title: "Senior .NET Developer (w/m/d)", company: "ACME"), CancellationToken.None);

        Assert.Equal(ProcessOutcome.Duplicate, outcome);
        Assert.Single(_alerts.Sent);
        Assert.Equal(2, _repo.Rows.Count);
        Assert.Equal(_repo.Rows[0].Id, _repo.Rows[1].DuplicateOfId);
    }

    [Fact]
    public async Task Duplicate_seen_again_is_already_seen()
    {
        await _processor.ProcessAsync(Job(source: "ba", id: "1"), CancellationToken.None);
        await _processor.ProcessAsync(Job(source: "arbeitnow", id: "x"), CancellationToken.None);

        var again = await _processor.ProcessAsync(Job(source: "arbeitnow", id: "x"), CancellationToken.None);

        Assert.Equal(ProcessOutcome.AlreadySeen, again);
        Assert.Single(_alerts.Sent);
    }

    [Fact]
    public async Task Concurrent_insert_is_treated_as_already_seen()
    {
        _repo.FailAdd = job => new DuplicateJobException(job.Posting.Source, job.Posting.SourceId);

        var outcome = await _processor.ProcessAsync(Job(), CancellationToken.None);

        Assert.Equal(ProcessOutcome.AlreadySeen, outcome);
        Assert.Empty(_alerts.Sent);
    }
}
