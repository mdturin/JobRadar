namespace JobRadar.Core;

/// <summary>A job as read from one source, before deduplication and scoring.</summary>
/// <param name="Country">ISO 3166-1 alpha-2 code (see <see cref="CountryCodes"/>), or null when the source does not say.</param>
public sealed record JobPosting(
    string Source,
    string SourceId,
    string Title,
    string Company,
    string? City,
    string? Country,
    bool IsRemote,
    string? Description,
    DateOnly? PostedOn,
    Uri Url);
