namespace JobRadar.Core;

/// <summary>A job as read from one source, before deduplication and scoring.</summary>
public sealed record JobPosting(
    string Source,
    string SourceId,
    string Title,
    string Company,
    string? City,
    bool IsRemote,
    string? Description,
    DateOnly? PostedOn,
    Uri Url);
