namespace JobRadar.Core.Processing;

/// <summary>Deduplicates, scores, stores and alerts one job. Safe to run more than once for the same job.</summary>
/// <remarks>
/// Jobs with the same fingerprint form a group led by one primary row. A group alerts at most once: through the
/// primary when it matches, otherwise through the first matching duplicate, which then marks the primary as alerted.
/// </remarks>
public sealed class JobProcessor(IJobRepository repo, IAlertSender alerts, IJobFeed feed, JobScorer scorer, TimeProvider time)
{
    public async Task<ProcessOutcome> ProcessAsync(JobPosting job, CancellationToken ct)
    {
        try
        {
            return await ProcessOnceAsync(job, ct);
        }
        catch (DuplicateFingerprintException)
        {
            // Another worker stored the same job as primary a moment ago; the second pass files this one as its duplicate.
            return await ProcessOnceAsync(job, ct);
        }
    }

    private async Task<ProcessOutcome> ProcessOnceAsync(JobPosting job, CancellationToken ct)
    {
        var existing = await repo.FindAsync(job.Source, job.SourceId, ct);
        if (existing is not null)
        {
            return await RetryAlertIfPendingAsync(existing, job, ct);
        }

        var fingerprint = JobFingerprint.Compute(job.Company, job.Title, job.City);
        var match = scorer.Score(job);
        var primary = await repo.FindPrimaryByFingerprintAsync(fingerprint, ct);

        if (match.IsMatch)
        {
            // Before storing: if the next step fails, the retry publishes again. The other order could lose the job.
            // Duplicates go out too, because the second source may be the one with the direct apply link.
            await feed.PublishAsync(new FoundJob(job, fingerprint), ct);
        }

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
            if (!match.IsMatch || !GroupStillOwesAlert(primary))
            {
                return ProcessOutcome.Duplicate;
            }

            await AlertAsync(primary.Id, job, match, ct);
            return ProcessOutcome.DuplicateAlerted;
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
        if (!existing.IsMatch || existing.AlertedAt is not null)
        {
            return ProcessOutcome.AlreadySeen;
        }

        if (existing.DuplicateOfId is null)
        {
            await AlertAsync(existing.Id, job, scorer.Score(job), ct);
            return ProcessOutcome.AlertRetried;
        }

        var primary = await repo.FindPrimaryByFingerprintAsync(existing.Fingerprint, ct);
        if (primary is null || !GroupStillOwesAlert(primary))
        {
            return ProcessOutcome.AlreadySeen;
        }

        await AlertAsync(primary.Id, job, scorer.Score(job), ct);
        return ProcessOutcome.AlertRetried;
    }

    /// <summary>A matching primary owns its own alert; a non-matching one leaves it to the first matching duplicate.</summary>
    private static bool GroupStillOwesAlert(StoredJob primary) => !primary.IsMatch && primary.AlertedAt is null;

    private async Task AlertAsync(long markId, JobPosting job, MatchResult match, CancellationToken ct)
    {
        await alerts.SendAsync(new JobAlert(job.Title, job.Company, job.City, job.IsRemote, match.Score, match.Reasons, job.Url), ct);
        await repo.MarkAlertedAsync(markId, time.GetUtcNow(), ct);
    }

    private NewJob ToNewJob(JobPosting job, string fingerprint, MatchResult match, long? duplicateOfId) =>
        new(job, fingerprint, match, LanguageHints.IsEnglishFriendly(job), SkillExtractor.Extract(job), duplicateOfId, time.GetUtcNow());
}
