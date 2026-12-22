using System.Globalization;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using JobRadar.Core;
using JobRadar.Core.Fetching;
using JobRadar.Sources.Boards;

namespace JobRadar.Sources.JobTech;

/// <summary>Reads Swedish job ads (Platsbanken) from the open JobSearch API of Arbetsförmedlingen. It needs no key.</summary>
public sealed class JobTechSource(HttpClient http) : IJobSource
{
    private const string SourceName = "jobtech";
    private const string Sweden = "SE";
    private const int PageSize = 100;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public string Name => SourceName;

    public async IAsyncEnumerable<JobPosting> FetchAsync(JobSearch search, [EnumeratorCancellation] CancellationToken ct)
    {
        var since = search.Since.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T00:00:00";
        foreach (var keyword in search.Keywords)
        {
            for (var page = 0; page < search.MaxPagesPerKeyword; page++)
            {
                var url = $"search?q={Uri.EscapeDataString(keyword)}&published-after={Uri.EscapeDataString(since)}&sort=pubdate-desc&limit={PageSize}&offset={page * PageSize}";
                var ads = (await http.GetFromJsonAsync<SearchResult>(url, Json, ct))?.Hits ?? [];
                foreach (var ad in ads)
                {
                    if (IsAbroad(ad))
                    {
                        continue;
                    }

                    // The API matches more loosely than the radar (synonyms, employer names), so the keyword check runs again.
                    if (ToBoardJob(ad).ToPosting(search.Keywords, [Sweden]) is { } posting)
                    {
                        yield return posting;
                    }
                }

                if (ads.Count < PageSize)
                {
                    break;
                }
            }
        }
    }

    private static bool IsAbroad(Ad ad) =>
        ad.WorkplaceAddress?.Country is { Length: > 0 } country && CountryNames.ToCode(country) != Sweden;

    /// <summary>The employer's own form when the ad has a usable link to it, else the ad.</summary>
    private static string? ApplyLink(Ad ad) =>
        ad.ApplicationDetails?.Url is { Length: <= BoardJob.MaxUrlLength } url && Uri.IsWellFormedUriString(url, UriKind.Absolute) ? url : ad.WebpageUrl;

    private static BoardJob ToBoardJob(Ad ad) =>
        new(
            SourceName,
            ad.Id,
            ad.Headline,
            ad.Employer?.Name,
            [new BoardLocation(ad.WorkplaceAddress?.City ?? ad.WorkplaceAddress?.Municipality, CountryNames.ToCode(ad.WorkplaceAddress?.Country))],
            // The API has no reliable remote flag.
            IsRemote: false,
            ad.Description?.Text ?? string.Empty,
            // Swedish local time without an offset. Only the date is used, so it must not be shifted.
            ad.PublicationDate is { } published ? new DateTimeOffset(published, TimeSpan.Zero) : null,
            ApplyLink(ad));

    private sealed record SearchResult(List<Ad>? Hits);

    private sealed record Ad(
        string? Id,
        string? Headline,
        string? WebpageUrl,
        DateTime? PublicationDate,
        AdDescription? Description,
        AdEmployer? Employer,
        AdAddress? WorkplaceAddress,
        AdApplication? ApplicationDetails);

    private sealed record AdDescription(string? Text);

    private sealed record AdEmployer(string? Name);

    private sealed record AdAddress(string? City, string? Municipality, string? Country);

    private sealed record AdApplication(string? Url);
}
