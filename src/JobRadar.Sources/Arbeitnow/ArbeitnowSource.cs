using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using JobRadar.Core;
using JobRadar.Core.Fetching;
using Microsoft.Extensions.Options;

namespace JobRadar.Sources.Arbeitnow;

/// <summary>
/// Reads the Arbeitnow job board. The API has no keyword search and covers all of Europe, so this source
/// pages through the newest jobs once and keeps German jobs that mention one of the search keywords.
/// </summary>
public sealed class ArbeitnowSource(HttpClient http, IOptions<ArbeitnowOptions> options) : IJobSource
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static readonly string[] CountryNames = ["germany", "deutschland", "allemagne"];

    private static readonly HashSet<string> GermanCities = new(StringComparer.OrdinalIgnoreCase)
    {
        "Berlin", "München", "Munich", "Hamburg", "Frankfurt", "Frankfurt am Main", "Köln", "Cologne", "Stuttgart",
        "Düsseldorf", "Leipzig", "Dresden", "Hannover", "Hanover", "Nürnberg", "Nuremberg", "Bremen", "Essen",
        "Dortmund", "Bonn", "Mannheim", "Karlsruhe", "Aachen", "Münster", "Augsburg", "Wiesbaden", "Mainz",
        "Heidelberg", "Darmstadt", "Freiburg", "Kiel", "Potsdam", "Regensburg", "Ulm", "Bielefeld", "Bochum",
        "Wuppertal", "Braunschweig", "Erlangen", "Ingolstadt", "Garching", "Walldorf", "Chemnitz", "Magdeburg",
    };

    public string Name => "arbeitnow";

    public async IAsyncEnumerable<JobPosting> FetchAsync(JobSearch search, [EnumeratorCancellation] CancellationToken ct)
    {
        var baseAddress = options.Value.BaseAddress;
        for (var page = 1; page <= search.MaxPagesPerKeyword; page++)
        {
            var response = await http.GetFromJsonAsync<ArbeitnowPage>(new Uri(baseAddress, $"api/job-board-api?page={page}"), Json, ct);
            var jobs = response?.Data ?? [];
            var anyRecent = false;

            foreach (var job in jobs)
            {
                var postedOn = DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds(job.CreatedAt).UtcDateTime);
                if (postedOn < search.Since)
                {
                    continue;
                }

                anyRecent = true;
                if (ToPosting(job, postedOn, search.Keywords) is { } posting)
                {
                    yield return posting;
                }
            }

            if (!anyRecent || response?.Links?.Next is null)
            {
                yield break;
            }
        }
    }

    /// <summary>True when the free-text location names Germany or starts with a known German city.</summary>
    public static bool IsGermany(string? location)
    {
        if (string.IsNullOrWhiteSpace(location))
        {
            return false;
        }

        if (CountryNames.Any(c => location.Contains(c, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        var cut = location.IndexOfAny([',', '(', '|', '/']);
        var first = (cut >= 0 ? location[..cut] : location).Trim();
        return GermanCities.Contains(first);
    }

    private static JobPosting? ToPosting(ArbeitnowJob job, DateOnly postedOn, IReadOnlyList<string> keywords)
    {
        if (string.IsNullOrWhiteSpace(job.Slug) || string.IsNullOrWhiteSpace(job.Title) || !Uri.TryCreate(job.Url, UriKind.Absolute, out var url))
        {
            return null;
        }

        if (!IsGermany(job.Location))
        {
            return null;
        }

        var tags = job.Tags ?? [];
        var description = HtmlText.ToPlainText(job.Description);
        if (tags.Count > 0)
        {
            description = $"{description}\nTags: {string.Join(", ", tags)}".TrimStart('\n');
        }

        var searchable = $"{job.Title}\n{description}";
        if (!keywords.Any(k => KeywordMatcher.Contains(searchable, k)))
        {
            return null;
        }

        return new JobPosting("arbeitnow", job.Slug, job.Title, job.CompanyName ?? string.Empty, job.Location!.Trim(), CountryCodes.Germany, job.Remote, description, postedOn, url);
    }
}
