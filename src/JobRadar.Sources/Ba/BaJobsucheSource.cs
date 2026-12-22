using System.Globalization;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text.Json;
using JobRadar.Core;
using JobRadar.Core.Fetching;
using Microsoft.Extensions.Options;

namespace JobRadar.Sources.Ba;

/// <summary>
/// Reads job offers from the Bundesagentur für Arbeit Jobsuche API. The API is unofficial, so the source
/// pages slowly, caps the number of pages and never fetches detail pages (v0.1).
/// </summary>
public sealed class BaJobsucheSource(HttpClient http, IOptions<BaJobsucheOptions> options, TimeProvider time) : IJobSource
{
    private const string ApiKey = "jobboerse-jobsuche";
    private const string UserAgent = "JobRadar/0.1";
    private const string GermanyName = "DEUTSCHLAND";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public string Name => "ba";

    public async IAsyncEnumerable<JobPosting> FetchAsync(JobSearch search, [EnumeratorCancellation] CancellationToken ct)
    {
        var settings = options.Value;
        var days = Math.Max(1, Today().DayNumber - search.Since.DayNumber);
        var firstRequest = true;

        foreach (var keyword in search.Keywords)
        {
            for (var page = 1; page <= search.MaxPagesPerKeyword; page++)
            {
                if (!firstRequest)
                {
                    await Task.Delay(settings.PageDelay, time, ct);
                }

                firstRequest = false;
                var jobs = await GetPageAsync(keyword, days, page, settings.PageSize, ct);
                foreach (var job in jobs)
                {
                    if (ToPosting(job) is { } posting)
                    {
                        yield return posting;
                    }
                }

                if (jobs.Count < settings.PageSize)
                {
                    break;
                }
            }
        }
    }

    private async Task<IReadOnlyList<BaJob>> GetPageAsync(string keyword, int days, int page, int size, CancellationToken ct)
    {
        var url = $"pc/v6/jobs?was={Uri.EscapeDataString(keyword)}&angebotsart=1&veroeffentlichtseit={days}&page={page}&size={size}";
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("X-API-Key", ApiKey);
        request.Headers.UserAgent.ParseAdd(UserAgent);

        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        if (response.StatusCode == HttpStatusCode.NoContent)
        {
            return [];
        }

        var body = await response.Content.ReadAsStringAsync(ct);
        if (string.IsNullOrWhiteSpace(body))
        {
            return [];
        }

        return JsonSerializer.Deserialize<BaSearchResponse>(body, Json)?.Ergebnisliste ?? [];
    }

    private static JobPosting? ToPosting(BaJob job)
    {
        if (string.IsNullOrWhiteSpace(job.Referenznummer) || string.IsNullOrWhiteSpace(job.StellenangebotsTitel))
        {
            return null;
        }

        var postedOn = DateOnly.TryParseExact(job.DatumErsteVeroeffentlichung, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : (DateOnly?)null;

        var address = job.Stellenlokationen?.FirstOrDefault()?.Adresse;
        return new JobPosting(
            "ba",
            job.Referenznummer,
            job.StellenangebotsTitel,
            job.Firma ?? string.Empty,
            address?.Ort,
            IsGermany(address?.Land) ? CountryCodes.Germany : null,
            job.Homeofficemoeglich == true,
            null,
            postedOn,
            new Uri($"https://www.arbeitsagentur.de/jobsuche/jobdetail/{Uri.EscapeDataString(job.Referenznummer)}"));
    }

    private static bool IsGermany(string? land) => string.Equals(land, GermanyName, StringComparison.OrdinalIgnoreCase);

    private DateOnly Today() => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
}
