using System.Web;
using JobRadar.Core;
using JobRadar.Core.Fetching;
using JobRadar.Sources.JobTech;
using static JobRadar.Sources.Tests.Boards.BoardTestHelper;

namespace JobRadar.Sources.Tests;

public class JobTechSourceTests
{
    private static string Ad(string id = "1", string headline = "C# Utvecklare", string country = "Sverige", string applyUrl = "\"https://example.se/apply/1\"") =>
        $$"""
        {"id":"{{id}}","headline":"{{headline}}","webpage_url":"https://arbetsformedlingen.se/platsbanken/annonser/{{id}}","publication_date":"2026-12-22T00:30:00","description":{"text":"Vi söker dig"},"employer":{"name":"Example AB"},"workplace_address":{"city":null,"municipality":"Lund","country":"{{country}}"},"application_details":{"url":{{applyUrl}}} }
        """;

    private static StubHttpHandler Handler(params string[] ads) => new(_ => StubHttpHandler.Json($$"""{"hits":[{{string.Join(',', ads)}}]}"""));

    private static JobTechSource Source(StubHttpHandler handler) => new(new HttpClient(handler) { BaseAddress = new JobTechOptions().BaseAddress });

    private static JobSearch Search(int maxPages = 5) => new(["C#"], new DateOnly(2026, 12, 22), maxPages);

    [Fact]
    public async Task Maps_fields_and_prefers_the_employers_apply_link()
    {
        var job = Assert.Single(await FetchAll(Source(Handler(Ad())), Search()));

        Assert.Equal(
            new JobPosting(
                "jobtech", "1", "C# Utvecklare", "Example AB", "Lund", "SE", false,
                "Vi söker dig", new DateOnly(2026, 12, 22), new Uri("https://example.se/apply/1")),
            job);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"mailto\"")]
    [InlineData("LONG")]
    public async Task Without_a_usable_apply_link_the_ad_page_is_used(string applyUrl)
    {
        var job = Assert.Single(await FetchAll(Source(Handler(Ad(applyUrl: applyUrl == "LONG" ? $"\"https://example.se/{new string('u', 1000)}\"" : applyUrl))), Search()));

        Assert.Equal(new Uri("https://arbetsformedlingen.se/platsbanken/annonser/1"), job.Url);
    }

    [Fact]
    public async Task Asks_for_new_ads_with_an_escaped_keyword()
    {
        var handler = Handler();

        await FetchAll(Source(handler), Search());

        var request = Assert.Single(handler.Requests).RequestUri!;
        Assert.Contains("q=C%23&", request.AbsoluteUri, StringComparison.Ordinal);
        Assert.Equal("2026-12-22T00:00:00", HttpUtility.ParseQueryString(request.Query)["published-after"]);
    }

    [Fact]
    public async Task Drops_loose_matches_and_jobs_outside_sweden()
    {
        Assert.Empty(await FetchAll(Source(Handler(Ad(headline: "Java Utvecklare"), Ad(country: "Norge"), Ad(country: "Tyskland"))), Search()));
    }

    [Fact]
    public async Task Full_pages_are_followed_up_to_the_page_cap()
    {
        var handler = Handler([.. Enumerable.Range(1, 100).Select(i => Ad(i.ToString(System.Globalization.CultureInfo.InvariantCulture)))]);

        await FetchAll(Source(handler), Search(maxPages: 2));

        Assert.Equal(["0", "100"], handler.Requests.Select(r => HttpUtility.ParseQueryString(r.RequestUri!.Query)["offset"]));
    }
}
