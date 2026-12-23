using JobRadar.Core.Processing;
using JobRadar.Core.Tests.Fakes;
using Microsoft.Extensions.Time.Testing;

namespace JobRadar.Core.Tests;

public class JobProcessorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 5, 0, 0, TimeSpan.Zero);

    private readonly InMemoryJobRepository _repo = new();
    private readonly RecordingAlertSender _alerts = new();
    private readonly RecordingJobFeed _feed = new();
    private readonly JobProcessor _processor;

    public JobProcessorTests()
    {
        var scorer = new JobScorer(new FilterOptions { Must = [".NET"], Threshold = 50 });
        _processor = new JobProcessor(_repo, _alerts, _feed, scorer, new FakeTimeProvider(Now));
    }

    private static JobPosting Job(string source = "ba", string id = "1", string title = "Senior .NET Developer (m/w/d)", string company = "ACME GmbH") =>
        new(source, id, title, company, "Berlin", CountryCodes.Germany, false, null, new DateOnly(2026, 12, 12), new Uri($"https://example.com/{source}/{id}"));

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
    private JobProcessor ProcessorWithThreshold(int threshold) =>
        new(_repo, _alerts, _feed, new JobScorer(new FilterOptions { Must = [".NET"], Bonus = ["Azure"], Threshold = threshold }), new FakeTimeProvider(Now));

    private static JobPosting Described(string source, string id, string? description) =>
        new(source, id, "Senior .NET Developer", "ACME GmbH", "Berlin", CountryCodes.Germany, false, description, null, new Uri($"https://example.com/{source}/{id}"));

    [Fact]
    public async Task Concurrent_primary_with_same_fingerprint_is_stored_as_duplicate()
    {
        var job = Job();
        var fingerprint = JobFingerprint.Compute(job.Company, job.Title, job.City);
        StoredJob? rival = null;
        _repo.FailAdd = _ =>
        {
            // Another worker wins the race and stores the same job (other source) as primary first.
            _repo.FailAdd = null;
            rival = _repo.Seed("arbeitnow", "rival", fingerprint, isMatch: true);
            return null;
        };

        var outcome = await _processor.ProcessAsync(job, CancellationToken.None);

        Assert.Equal(ProcessOutcome.Duplicate, outcome);
        Assert.Empty(_alerts.Sent);
        Assert.Equal(rival!.Id, _repo.Rows.Single(r => r.Source == "ba").DuplicateOfId);
    }

    [Fact]
    public async Task Matching_duplicate_alerts_when_primary_did_not_match()
    {
        var processor = ProcessorWithThreshold(60);
        await processor.ProcessAsync(Described("ba", "1", null), CancellationToken.None);

        var outcome = await processor.ProcessAsync(Described("arbeitnow", "x", "We use Azure."), CancellationToken.None);

        Assert.Equal(ProcessOutcome.DuplicateAlerted, outcome);
        var alert = Assert.Single(_alerts.Sent);
        Assert.Equal(new Uri("https://example.com/arbeitnow/x"), alert.Url);
        Assert.Equal(Now, _repo.Rows.Single(r => r.Source == "ba").AlertedAt);
    }

    [Fact]
    public async Task Second_matching_duplicate_does_not_alert_again()
    {
        var processor = ProcessorWithThreshold(60);
        await processor.ProcessAsync(Described("ba", "1", null), CancellationToken.None);
        await processor.ProcessAsync(Described("arbeitnow", "x", "We use Azure."), CancellationToken.None);

        var outcome = await processor.ProcessAsync(Described("other", "y", "Azure again."), CancellationToken.None);

        Assert.Equal(ProcessOutcome.Duplicate, outcome);
        Assert.Single(_alerts.Sent);
    }

    [Fact]
    public async Task Matching_duplicate_alert_failure_is_retried()
    {
        var processor = ProcessorWithThreshold(60);
        await processor.ProcessAsync(Described("ba", "1", null), CancellationToken.None);
        _alerts.Fail = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => processor.ProcessAsync(Described("arbeitnow", "x", "We use Azure."), CancellationToken.None));

        _alerts.Fail = false;
        var retry = await processor.ProcessAsync(Described("arbeitnow", "x", "We use Azure."), CancellationToken.None);

        Assert.Equal(ProcessOutcome.AlertRetried, retry);
        Assert.Single(_alerts.Sent);
        Assert.Equal(2, _repo.Rows.Count);
    }

    [Fact]
    public async Task A_match_is_published_with_its_text_and_a_non_match_is_not()
    {
        await _processor.ProcessAsync(Described("ba", "1", "Full text"), CancellationToken.None);
        await _processor.ProcessAsync(Job(id: "2", title: "Java Developer"), CancellationToken.None);

        var found = Assert.Single(_feed.Published);
        Assert.Equal("Full text", found.Posting.Description);
        Assert.Equal(_repo.Rows[0].Fingerprint, found.Fingerprint);
    }

    [Fact]
    public async Task The_same_job_from_a_second_source_is_published_too()
    {
        await _processor.ProcessAsync(Job("ba", "1"), CancellationToken.None);
        await _processor.ProcessAsync(Job("greenhouse", "9"), CancellationToken.None);

        Assert.Equal(["ba", "greenhouse"], _feed.Published.Select(f => f.Posting.Source));
        Assert.Single(_feed.Published.Select(f => f.Fingerprint).Distinct());
    }

    [Fact]
    public async Task A_job_already_stored_is_not_published_again()
    {
        await _processor.ProcessAsync(Job(), CancellationToken.None);
        await _processor.ProcessAsync(Job(), CancellationToken.None);

        Assert.Single(_feed.Published);
    }

    [Fact]
    public async Task When_publishing_fails_the_job_is_not_stored_so_the_retry_publishes_it()
    {
        _feed.Fail = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => _processor.ProcessAsync(Job(), CancellationToken.None));
        Assert.Empty(_repo.Rows);

        _feed.Fail = false;
        await _processor.ProcessAsync(Job(), CancellationToken.None);

        Assert.Single(_feed.Published);
        Assert.Single(_repo.Rows);
    }
}
