using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using JobRadar.Core;
using JobRadar.Core.Fetching;

namespace JobRadar.Sources.Boards;

/// <summary>Reads one company's public Ashby board. It returns every open job, so <see cref="JobSearch.Since"/> is not used.</summary>
public sealed class AshbySource(HttpClient http, string board, IReadOnlyList<string> countries) : IJobSource
{
    private const string SourceName = "ashby";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public string Name => $"{SourceName}:{board}";

    public async IAsyncEnumerable<JobPosting> FetchAsync(JobSearch search, [EnumeratorCancellation] CancellationToken ct)
    {
        var url = new Uri($"https://api.ashbyhq.com/posting-api/job-board/{Uri.EscapeDataString(board)}");
        var response = await http.GetFromJsonAsync<AshbyBoard>(url, Json, ct);
        foreach (var job in response?.Jobs ?? [])
        {
            // An unlisted job is reachable by link only: the company does not advertise it.
            if (job.IsListed != false && ToBoardJob(job).ToPosting(search.Keywords, countries) is { } posting)
            {
                yield return posting;
            }
        }
    }

    private BoardJob ToBoardJob(AshbyJob job)
    {
        IEnumerable<AshbyLocation> all = [new AshbyLocation(job.Location, job.Address), .. job.SecondaryLocations ?? []];
        return new BoardJob(
            SourceName,
            job.Id,
            job.Title,
            // The API does not return the company's display name.
            board,
            all.Select(ToLocation).ToList(),
            // Hybrid jobs also have isRemote = true, so the workplace type decides when it is present.
            job.WorkplaceType is null ? job.IsRemote == true : job.WorkplaceType.Equals("Remote", StringComparison.OrdinalIgnoreCase),
            job.DescriptionPlain ?? string.Empty,
            job.PublishedAt,
            job.JobUrl);
    }

    private static BoardLocation ToLocation(AshbyLocation location)
    {
        var address = location.Address?.PostalAddress;
        return new BoardLocation(
            address?.AddressLocality ?? location.Location,
            CountryNames.ToCode(address?.AddressCountry) ?? CountryNames.FindInText(location.Location));
    }

    private sealed record AshbyBoard(List<AshbyJob>? Jobs);

    private sealed record AshbyJob(
        string? Id,
        string? Title,
        string? Location,
        AshbyAddress? Address,
        List<AshbyLocation>? SecondaryLocations,
        bool? IsListed,
        bool? IsRemote,
        string? WorkplaceType,
        string? DescriptionPlain,
        DateTimeOffset? PublishedAt,
        string? JobUrl);

    private sealed record AshbyLocation(string? Location, AshbyAddress? Address);

    private sealed record AshbyAddress(AshbyPostalAddress? PostalAddress);

    private sealed record AshbyPostalAddress(string? AddressLocality, string? AddressCountry);
}
