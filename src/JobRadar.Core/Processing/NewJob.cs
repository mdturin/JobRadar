namespace JobRadar.Core.Processing;

public sealed record NewJob(
    JobPosting Posting,
    string Fingerprint,
    MatchResult Match,
    bool IsEnglishFriendly,
    IReadOnlySet<string> Skills,
    long? DuplicateOfId,
    DateTimeOffset FirstSeenAt);
