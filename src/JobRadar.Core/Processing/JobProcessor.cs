namespace JobRadar.Core.Processing;

/// <summary>Deduplicates, scores, stores and alerts one job. Safe to run more than once for the same job.</summary>
public sealed class JobProcessor(IJobRepository repo, IAlertSender alerts, JobScorer scorer, TimeProvider time)
{
    public async Task<ProcessOutcome> ProcessAsync(JobPosting job, CancellationToken ct)
    {
        var existing = await repo.FindAsync(job.Source, job.SourceId, ct);
        if (existing is not null)
        {
            return await RetryAlertIfPendingAsync(existing, job, ct);
        }

        var fingerprint = JobFingerprint.Compute(job.Company, job.Title, job.City);
        var match = scorer.Score(job);
        var primary = await repo.FindPrimaryByFingerprintAsync(fingerprint, ct);

        StoredJob stored;
        try
        {
            stored = await repo.AddAsync(ToNewJob(job, fingerprint, match, primary?.Id), ct);
        }
        catch (DuplicateJobException)
        {
            return ProcessOutcome.AlreadySeen;
        }

        if (primary is not null)
        {
            return ProcessOutcome.Duplicate;
        }

        if (!match.IsMatch)
        {
            return ProcessOutcome.Stored;
        }

        await AlertAsync(stored.Id, job, match, ct);
        return ProcessOutcome.StoredAndAlerted;
    }

    private async Task<ProcessOutcome> RetryAlertIfPendingAsync(StoredJob existing, JobPosting job, CancellationToken ct)
    {
        if (!existing.IsMatch || existing.DuplicateOfId is not null || existing.AlertedAt is not null)
        {
            return ProcessOutcome.AlreadySeen;
        }

        await AlertAsync(existing.Id, job, scorer.Score(job), ct);
        return ProcessOutcome.AlertRetried;
    }

    private async Task AlertAsync(long id, JobPosting job, MatchResult match, CancellationToken ct)
    {
        await alerts.SendAsync(new JobAlert(job.Title, job.Company, job.City, job.IsRemote, match.Score, match.Reasons, job.Url), ct);
        await repo.MarkAlertedAsync(id, time.GetUtcNow(), ct);
    }

    private NewJob ToNewJob(JobPosting job, string fingerprint, MatchResult match, long? duplicateOfId) =>
        new(job, fingerprint, match, LanguageHints.IsEnglishFriendly(job), SkillExtractor.Extract(job), duplicateOfId, time.GetUtcNow());
}
