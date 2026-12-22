using System.Web;
using JobRadar.Core;
using JobRadar.Core.Fetching;
using JobRadar.Sources.Arbeitnow;
using Microsoft.Extensions.Options;

namespace JobRadar.Sources.Tests;

public class ArbeitnowSourceTests
{
    private const string EmptyLastPage = """{"data":[],"links":{"next":null},"meta":{"current_page":2}}""";

    private static ArbeitnowSource Source(StubHttpHandler handler)
    {
        var options = Options.Create(new ArbeitnowOptions());
        var http = new HttpClient(handler) { BaseAddress = options.Value.BaseAddress };
        return new ArbeitnowSource(http, options);
    }

    private static async Task<List<JobPosting>> FetchAll(IJobSource source, JobSearch search)
    {
        var jobs = new List<JobPosting>();
        await foreach (var job in source.FetchAsync(search, CancellationToken.None))
        {
            jobs.Add(job);
        }

        return jobs;
    }

    private static string Page(HttpRequestMessage request) => HttpUtility.ParseQueryString(request.RequestUri!.Query)["page"]!;

    private static StubHttpHandler FixtureThenEmpty() =>
        new(r => StubHttpHandler.Json(Page(r) == "1" ? StubHttpHandler.Fixture("arbeitnow-page1.json") : EmptyLastPage));

    [Fact]
    public async Task Arbeitnow_maps_fields()
    {
        var jobs = await FetchAll(Source(FixtureThenEmpty()), new JobSearch([".NET", "C#"], new DateOnly(2026, 12, 12), 5));

        var job = Assert.Single(jobs);
        Assert.Equal("arbeitnow", job.Source);
        Assert.Equal("synthetic-senior-net-developer-berlin-123", job.SourceId);
        Assert.Equal("Senior .NET Developer (m/w/d)", job.Title);
        Assert.Equal("Example Software GmbH", job.Company);
        Assert.Equal("Berlin, Germany", job.City);
        Assert.Equal(CountryCodes.Germany, job.Country);
        Assert.False(job.IsRemote);
        Assert.Equal(new DateOnly(2026, 12, 12), job.PostedOn);
        Assert.Equal(new Uri("https://www.arbeitnow.com/jobs/companies/example-software/synthetic-senior-net-developer-berlin-123"), job.Url);
        Assert.Equal(
            "We build cloud services with C#, ASP.NET Core and Azure.\nOur team works in English & you will own backend APIs.\nTags: Software Development, C#",
            job.Description);
    }

    [Fact]
    public async Task Arbeitnow_keeps_only_keyword_matches()
    {
        var jobs = await FetchAll(Source(FixtureThenEmpty()), new JobSearch(["SEO"], new DateOnly(2026, 12, 12), 5));

        Assert.Equal(["seo-geo-manager-nutrition-science-all-genders-berlin-108245"], jobs.Select(j => j.SourceId));
    }

    [Fact]
    public async Task Arbeitnow_drops_jobs_outside_germany()
    {
        // "Senior" matches the Berlin job and the Dutch job; only the German one is kept.
        var jobs = await FetchAll(Source(FixtureThenEmpty()), new JobSearch(["Senior"], new DateOnly(2026, 12, 12), 5));

        Assert.Equal(["synthetic-senior-net-developer-berlin-123"], jobs.Select(j => j.SourceId));
    }

    [Fact]
    public async Task Arbeitnow_follows_next_link_until_null()
    {
        var handler = FixtureThenEmpty();

        await FetchAll(Source(handler), new JobSearch([".NET"], new DateOnly(2026, 12, 12), 5));

        Assert.Equal(["1", "2"], handler.Requests.Select(Page));
    }

    [Fact]
    public async Task Arbeitnow_stops_when_page_older_than_since()
    {
        var handler = FixtureThenEmpty();

        var jobs = await FetchAll(Source(handler), new JobSearch([".NET", "SEO"], new DateOnly(2026, 12, 13), 5));

        Assert.Empty(jobs);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task Arbeitnow_stops_at_max_pages_once_for_all_keywords()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json(StubHttpHandler.Fixture("arbeitnow-page1.json")));

        await FetchAll(Source(handler), new JobSearch([".NET", "C#", "SEO"], new DateOnly(2026, 12, 12), 2));

        Assert.Equal(["1", "2"], handler.Requests.Select(Page));
    }

    [Theory]
    [InlineData("Berlin", true)]
    [InlineData("Berlin, Berlin, Allemagne", true)]
    [InlineData("Frankfurt (Remote)", true)]
    [InlineData("Munich, Bavaria, Germany", true)]
    [InlineData("Düsseldorf", true)]
    [InlineData("Hamburg, Deutschland", true)]
    [InlineData("Amsterdam, Noord-Holland, Netherlands", false)]
    [InlineData("Basel, Basel-Stadt, Switzerland", false)]
    [InlineData("", false)]
    public void IsGermany_recognises_german_locations(string location, bool expected)
    {
        Assert.Equal(expected, ArbeitnowSource.IsGermany(location));
    }
}
