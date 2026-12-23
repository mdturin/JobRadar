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

    /// <summary>Returns null when the job is incomplete, matches no keyword, or is only in countries that are not wanted.</summary>
    public JobPosting? ToPosting(IReadOnlyList<string> keywords, IReadOnlyList<string> countries)
    {
        if (string.IsNullOrWhiteSpace(Id) || string.IsNullOrWhiteSpace(Title) || !Uri.TryCreate(Url, UriKind.Absolute, out var url))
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
            Title.Trim(),
            Company?.Trim() ?? string.Empty,
            string.IsNullOrWhiteSpace(location.City) ? null : location.City.Trim(),
            location.Country,
            IsRemote,
            Description.Length > MaxDescriptionLength ? Description[..MaxDescriptionLength] : Description,
            PostedAt is { } at ? DateOnly.FromDateTime(at.UtcDateTime) : null,
            url);
    }

    /// <summary>A country the board does not name is kept: a missed job is worse than an extra one.</summary>
    public static bool IsWanted(string? country, IReadOnlyList<string> countries) =>
        country is null || countries.Contains(country, StringComparer.OrdinalIgnoreCase);
}
