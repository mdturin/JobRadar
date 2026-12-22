using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using JobRadar.Core;
using JobRadar.Core.Fetching;

namespace JobRadar.Sources.Boards;

/// <summary>
/// Reads one company's public SmartRecruiters postings. The list has no descriptions, so each job the board's own
/// search finds in a wanted country costs one more request. <see cref="JobSearch.Since"/> is not used: the list holds every open job.
/// </summary>
/// <remarks>The API answers an unknown company with an empty list, not an error, so a typo looks like "no jobs".</remarks>
public sealed class SmartRecruitersSource(HttpClient http, string company, IReadOnlyList<string> countries, TimeProvider time) : IJobSource
{
    private const string SourceName = "smartrecruiters";
    private const int PageSize = 100;

    /// <summary>Only a stop for a broken API. <see cref="JobSearch.MaxPagesPerKeyword"/> is meant for job sites and would cut a large company short.</summary>
    private const int MaxPages = 50;
    private static readonly TimeSpan DetailDelay = TimeSpan.FromMilliseconds(200);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly string _postingsUrl = $"https://api.smartrecruiters.com/v1/companies/{Uri.EscapeDataString(company)}/postings";

    public string Name => $"{SourceName}:{company}";

    public async IAsyncEnumerable<JobPosting> FetchAsync(JobSearch search, [EnumeratorCancellation] CancellationToken ct)
    {
        var seen = new HashSet<string>();
        var unreadable = 0;
        foreach (var keyword in search.Keywords)
        {
            await foreach (var summary in SearchAsync(keyword, ct))
            {
                if (string.IsNullOrWhiteSpace(summary.Id)
                    || !seen.Add(summary.Id)
                    || !BoardJob.IsWanted(CountryNames.ToCode(summary.Location?.Country), countries))
                {
                    continue;
                }

                await Task.Delay(DetailDelay, time, ct);
                Posting? detail;
                try
                {
                    detail = await GetDetailAsync(summary.Id, ct);
                }
                catch (Exception ex) when (ex is HttpRequestException or JsonException)
                {
                    unreadable++;
                    continue;
                }

                if (detail is not null && ToBoardJob(detail).ToPosting(search.Keywords, countries) is { } posting)
                {
                    yield return posting;
                }
            }
        }

        // Reported at the end, so one broken posting does not hide the ones after it.
        if (unreadable > 0)
        {
            throw new HttpRequestException($"{unreadable} postings of {company} could not be read; the others were.");
        }
    }

    private async IAsyncEnumerable<Posting> SearchAsync(string keyword, [EnumeratorCancellation] CancellationToken ct)
    {
        for (var page = 0; page < MaxPages; page++)
        {
            var url = new Uri($"{_postingsUrl}?q={Uri.EscapeDataString(keyword)}&limit={PageSize}&offset={page * PageSize}");
            var jobs = (await http.GetFromJsonAsync<PostingList>(url, Json, ct))?.Content ?? [];
            foreach (var job in jobs)
            {
                yield return job;
            }

            if (jobs.Count < PageSize)
            {
                yield break;
            }
        }
    }

    private async Task<Posting?> GetDetailAsync(string id, CancellationToken ct)
    {
        using var response = await http.GetAsync(new Uri($"{_postingsUrl}/{Uri.EscapeDataString(id)}"), ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null; // Closed between the search and this request.
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<Posting>(Json, ct);
    }

    private BoardJob ToBoardJob(Posting job)
    {
        var sections = job.JobAd?.Sections;
        var html = string.Join(
            "<br>",
            // The text about the company comes last, because a long description is cut at the end.
            new[] { sections?.JobDescription, sections?.Qualifications, sections?.AdditionalInformation, sections?.CompanyDescription }
                .Select(s => s?.Text)
                .Where(text => !string.IsNullOrWhiteSpace(text)));
        return new BoardJob(
            SourceName,
            job.Id,
            job.Name,
            job.Company?.Name ?? company,
            [new BoardLocation(job.Location?.City, CountryNames.ToCode(job.Location?.Country))],
            job.Location?.Remote == true,
            HtmlText.ToPlainText(html),
            job.ReleasedDate,
            job.PostingUrl);
    }

    private sealed record PostingList(List<Posting>? Content);

    private sealed record Posting(
        string? Id,
        string? Name,
        PostingCompany? Company,
        PostingLocation? Location,
        DateTimeOffset? ReleasedDate,
        string? PostingUrl,
        PostingAd? JobAd);

    private sealed record PostingCompany(string? Name);

    private sealed record PostingLocation(string? City, string? Country, bool? Remote);

    private sealed record PostingAd(PostingSections? Sections);

    private sealed record PostingSections(PostingSection? CompanyDescription, PostingSection? JobDescription, PostingSection? Qualifications, PostingSection? AdditionalInformation);

    private sealed record PostingSection(string? Text);
}
