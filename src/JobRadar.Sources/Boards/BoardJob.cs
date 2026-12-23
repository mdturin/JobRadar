using JobRadar.Core;

namespace JobRadar.Sources.Boards;

internal sealed record BoardLocation(string? City, string? Country);

/// <summary>A job from a company board, before the keyword and country checks that all boards share.</summary>
internal sealed record BoardJob(
    string Source,
    string? Id,
    string? Title,
    string? Company,
    IReadOnlyList<BoardLocation> Locations,
    bool IsRemote,
    string Description,
    DateTimeOffset? PostedAt,
    string? Url)
{
    /// <summary>Keeps a job and its description under the 64 KiB limit of a Storage queue message, even fully escaped.</summary>
    internal const int MaxDescriptionLength = 10_000;

    // The column widths of the Jobs table. A longer value could never be stored, so the job would come back every day.
    internal const int MaxTitleLength = 400;
    internal const int MaxCompanyLength = 300;
    internal const int MaxCityLength = 200;
    internal const int MaxUrlLength = 1000;

    /// <summary>Returns null when the job is incomplete, matches no keyword, or is only in countries that are not wanted.</summary>
    public JobPosting? ToPosting(IReadOnlyList<string> keywords, IReadOnlyList<string> countries)
    {
        if (string.IsNullOrWhiteSpace(Id) || string.IsNullOrWhiteSpace(Title) || !Uri.TryCreate(Url, UriKind.Absolute, out var url)
            || url.AbsoluteUri.Length > MaxUrlLength)
        {
            return null;
        }

        var searchable = $"{Title}\n{Description}";
        if (!keywords.Any(k => KeywordMatcher.Contains(searchable, k)))
        {
            return null;
        }

        var location = Locations.Count == 0
            ? new BoardLocation(null, null)
            : Locations.FirstOrDefault(l => IsWanted(l.Country, countries));
        if (location is null)
        {
            return null;
        }

        return new JobPosting(
            Source,
            Id,
            Cut(Title.Trim(), MaxTitleLength),
            Cut(Company?.Trim() ?? string.Empty, MaxCompanyLength),
            string.IsNullOrWhiteSpace(location.City) ? null : Cut(location.City.Trim(), MaxCityLength),
            location.Country,
            IsRemote,
            Cut(Description, MaxDescriptionLength),
            PostedAt is { } at ? DateOnly.FromDateTime(at.UtcDateTime) : null,
            url);
    }

    private static string Cut(string value, int maxLength) => value.Length > maxLength ? value[..maxLength] : value;

    /// <summary>A country the board does not name is kept: a missed job is worse than an extra one.</summary>
    public static bool IsWanted(string? country, IReadOnlyList<string> countries) =>
        country is null || countries.Contains(country, StringComparer.OrdinalIgnoreCase);
}
