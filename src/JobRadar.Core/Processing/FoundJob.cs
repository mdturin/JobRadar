namespace JobRadar.Core.Processing;

/// <summary>A matching job as published to <see cref="IJobFeed"/>.</summary>
/// <param name="Fingerprint">Equal for the same job from different sources (see <see cref="JobFingerprint"/>).</param>
public sealed record FoundJob(JobPosting Posting, string Fingerprint);
