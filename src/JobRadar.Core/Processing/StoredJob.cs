namespace JobRadar.Core.Processing;

public sealed record StoredJob(long Id, string Source, string SourceId, string Fingerprint, bool IsMatch, long? DuplicateOfId, DateTimeOffset? AlertedAt);
