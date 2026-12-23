using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using JobRadar.Core;
using JobRadar.Core.Fetching;

namespace JobRadar.Sources.Boards;

/// <summary>Reads one company's public Greenhouse board. It returns every open job, so <see cref="JobSearch.Since"/> is not used.</summary>
public sealed class GreenhouseSource(HttpClient http, string board, IReadOnlyList<string> countries) : IJobSource
{
    private const string SourceName = "greenhouse";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public string Name => $"{SourceName}:{board}";

    public async IAsyncEnumerable<JobPosting> FetchAsync(JobSearch search, [EnumeratorCancellation] CancellationToken ct)
    {
        var url = new Uri($"https://boards-api.greenhouse.io/v1/boards/{Uri.EscapeDataString(board)}/jobs?content=true");
        var response = await http.GetFromJsonAsync<GreenhouseBoard>(url, Json, ct);
        foreach (var job in response?.Jobs ?? [])
        {
            if (ToBoardJob(job).ToPosting(search.Keywords, countries) is { } posting)
            {
                yield return posting;
            }
        }
    }

    private BoardJob ToBoardJob(GreenhouseJob job)
    {
        var location = job.Location?.Name ?? string.Empty;
        var locations = location
            .Split([';', '|'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(l => new BoardLocation(l, CountryNames.FindInText(l)))
            .ToList();
        return new BoardJob(
            SourceName,
            job.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            job.Title,
            job.CompanyName ?? board,
            locations,
            KeywordMatcher.Contains(location, "remote"),
            // The API returns HTML that is itself HTML-encoded.
            HtmlText.ToPlainText(WebUtility.HtmlDecode(job.Content)),
            job.FirstPublished,
            job.AbsoluteUrl);
    }

    private sealed record GreenhouseBoard(List<GreenhouseJob>? Jobs);

    private sealed record GreenhouseJob(
        long Id,
        string? Title,
        string? CompanyName,
        GreenhouseLocation? Location,
        string? Content,
        DateTimeOffset? FirstPublished,
        string? AbsoluteUrl);

    private sealed record GreenhouseLocation(string? Name);
}
