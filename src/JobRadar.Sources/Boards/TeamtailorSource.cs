using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using JobRadar.Core;
using JobRadar.Core.Fetching;

namespace JobRadar.Sources.Boards;

/// <summary>
/// Reads the JSON feed of one Teamtailor career site. The feed lists every open job, so <see cref="JobSearch.Since"/>
/// is not used.
/// </summary>
public sealed class TeamtailorSource(HttpClient http, string host, IReadOnlyList<string> countries) : IJobSource
{
    private const string SourceName = "teamtailor";
    private const int MaxPages = 50;
    private const string RemoteLocationType = "TELECOMMUTE";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public string Name => $"{SourceName}:{host}";

    public async IAsyncEnumerable<JobPosting> FetchAsync(JobSearch search, [EnumeratorCancellation] CancellationToken ct)
    {
        Uri? next = new($"https://{host}/jobs.json");
        for (var page = 0; next is not null && page < MaxPages; page++)
        {
            var feed = await http.GetFromJsonAsync<TeamtailorFeed>(next, Json, ct);
            foreach (var item in feed?.Items ?? [])
            {
                if (ToBoardJob(item, feed?.Title).ToPosting(search.Keywords, countries) is { } posting)
                {
                    yield return posting;
                }
            }

            next = NextPage(feed?.NextUrl);
        }
    }

    /// <summary>The address comes from the feed, so it is only followed on the same site.</summary>
    private Uri? NextPage(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var next) && next.Scheme == Uri.UriSchemeHttps && next.Host.Equals(host, StringComparison.OrdinalIgnoreCase)
            ? next
            : null;

    private static BoardJob ToBoardJob(TeamtailorItem item, string? feedTitle) =>
        new(
            SourceName,
            item.Id,
            item.Title,
            item.JobPosting?.HiringOrganization?.Name ?? feedTitle,
            (item.JobPosting?.JobLocation ?? [])
                .Select(l => new BoardLocation(l.Address?.AddressLocality, CountryNames.ToCode(l.Address?.AddressCountry)))
                .ToList(),
            item.JobPosting?.JobLocationType == RemoteLocationType,
            HtmlText.ToPlainText(item.ContentHtml),
            item.DatePublished,
            item.Url);

    private sealed record TeamtailorFeed(string? Title, List<TeamtailorItem>? Items, [property: JsonPropertyName("next_url")] string? NextUrl);

    private sealed record TeamtailorItem(
        string? Id,
        string? Title,
        string? Url,
        [property: JsonPropertyName("date_published")] DateTimeOffset? DatePublished,
        [property: JsonPropertyName("content_html")] string? ContentHtml,
        [property: JsonPropertyName("_jobposting")] TeamtailorJobPosting? JobPosting);

    private sealed record TeamtailorJobPosting(TeamtailorOrganization? HiringOrganization, List<TeamtailorPlace>? JobLocation, string? JobLocationType);

    private sealed record TeamtailorOrganization(string? Name);

    private sealed record TeamtailorPlace(TeamtailorAddress? Address);

    private sealed record TeamtailorAddress(string? AddressLocality, string? AddressCountry);
}
