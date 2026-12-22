using System.Net;
using System.Web;
using JobRadar.Core;
using JobRadar.Core.Fetching;
using JobRadar.Sources.Ba;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace JobRadar.Sources.Tests;

public class BaJobsucheSourceTests
{
    private static readonly FakeTimeProvider Time = new(new DateTimeOffset(2026, 12, 13, 5, 0, 0, TimeSpan.Zero));

    private static BaJobsucheSource Source(StubHttpHandler handler, int pageSize = 100)
    {
        var options = Options.Create(new BaJobsucheOptions { PageSize = pageSize, PageDelay = TimeSpan.Zero });
        var http = new HttpClient(handler) { BaseAddress = options.Value.BaseAddress };
        return new BaJobsucheSource(http, options, Time);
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

    private static JobSearch Search(params string[] keywords) => new(keywords, new DateOnly(2026, 12, 12), 5);

    private static string Query(HttpRequestMessage request, string name) =>
        HttpUtility.ParseQueryString(request.RequestUri!.Query)[name]!;

    [Fact]
    public async Task Ba_maps_fixture_fields()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json(StubHttpHandler.Fixture("ba-search-page1.json")));

        var jobs = await FetchAll(Source(handler), Search(".NET"));

        Assert.Equal(3, jobs.Count);
        Assert.Equal(
            new JobPosting(
                "ba",
                "12265-407431_JB5320693-S",
                "Softwareentwickler C# / .NET (m/w/d)",
                "FERCHAU GmbH Niederlassung Hannover",
                "Hannover",
                CountryCodes.Germany,
                false,
                null,
                new DateOnly(2026, 12, 11),
                new Uri("https://www.arbeitsagentur.de/jobsuche/jobdetail/12265-407431_JB5320693-S")),
            jobs[0]);
        Assert.True(jobs[2].IsRemote);
        Assert.Equal("Chemnitz, Sachsen", jobs[2].City);
        Assert.Equal("ESKA Automotive GmbH", jobs[2].Company);
    }

    [Theory]
    [InlineData("\"DEUTSCHLAND\"", CountryCodes.Germany)]
    [InlineData("\"Deutschland\"", CountryCodes.Germany)]
    [InlineData("\"ÖSTERREICH\"", null)]
    [InlineData("null", null)]
    public async Task Ba_country_is_set_only_when_the_address_says_germany(string land, string? expected)
    {
        var body = """{"ergebnisliste":[{"referenznummer":"1","stellenangebotsTitel":".NET","stellenlokationen":[{"adresse":{"ort":"X","land":LAND}}]}]}""".Replace("LAND", land, StringComparison.Ordinal);
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json(body));

        var job = Assert.Single(await FetchAll(Source(handler), Search(".NET")));

        Assert.Equal(expected, job.Country);
    }

    [Fact]
    public async Task Ba_sends_api_key_and_query()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json(StubHttpHandler.Fixture("ba-search-empty.json")));

        await FetchAll(Source(handler), new JobSearch(["C#"], new DateOnly(2026, 12, 10), 5));

        var request = Assert.Single(handler.Requests);
        Assert.Equal("jobboerse-jobsuche", Assert.Single(request.Headers.GetValues("X-API-Key")));
        Assert.Equal("JobRadar/0.1", request.Headers.UserAgent.ToString());
        Assert.Equal("/jobboerse/jobsuche-service/pc/v6/jobs", request.RequestUri!.AbsolutePath);
        Assert.Contains("was=C%23", request.RequestUri.AbsoluteUri);
        Assert.Equal("C#", Query(request, "was"));
        Assert.Equal("1", Query(request, "angebotsart"));
        Assert.Equal("1", Query(request, "page"));
        Assert.Equal("100", Query(request, "size"));
        Assert.Equal("3", Query(request, "veroeffentlichtseit"));
    }

    [Fact]
    public async Task Ba_published_since_is_at_least_one_day()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json(StubHttpHandler.Fixture("ba-search-empty.json")));

        await FetchAll(Source(handler), new JobSearch([".NET"], new DateOnly(2026, 12, 13), 5));

        Assert.Equal("1", Query(handler.Requests[0], "veroeffentlichtseit"));
    }

    [Fact]
    public async Task Ba_requests_next_page_when_page_is_full()
    {
        var page1 = StubHttpHandler.Fixture("ba-search-page1.json");
        var empty = StubHttpHandler.Fixture("ba-search-empty.json");
        var handler = new StubHttpHandler(r => StubHttpHandler.Json(Query(r, "page") == "1" ? page1 : empty));

        var jobs = await FetchAll(Source(handler, pageSize: 3), Search(".NET"));

        Assert.Equal(3, jobs.Count);
        Assert.Equal(["1", "2"], handler.Requests.Select(r => Query(r, "page")));
    }

    [Fact]
    public async Task Ba_stops_at_max_pages()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json(StubHttpHandler.Fixture("ba-search-page1.json")));

        await FetchAll(Source(handler, pageSize: 3), new JobSearch([".NET"], new DateOnly(2026, 12, 12), 2));

        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task Ba_stops_when_page_not_full()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json(StubHttpHandler.Fixture("ba-search-page1.json")));

        await FetchAll(Source(handler, pageSize: 100), Search(".NET"));

        Assert.Single(handler.Requests);
    }

    [Theory]
    [InlineData("no-content")]
    [InlineData("empty-body")]
    [InlineData("no-list")]
    public async Task Ba_EmptyOrNoContent_YieldsNothing(string kind)
    {
        var handler = new StubHttpHandler(_ => kind switch
        {
            "no-content" => new HttpResponseMessage(HttpStatusCode.NoContent),
            "empty-body" => StubHttpHandler.Json(string.Empty),
            _ => StubHttpHandler.Json(StubHttpHandler.Fixture("ba-search-empty.json")),
        });

        var jobs = await FetchAll(Source(handler), Search(".NET"));

        Assert.Empty(jobs);
    }

    [Fact]
    public async Task Ba_server_error_throws()
    {
        var handler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));

        await Assert.ThrowsAsync<HttpRequestException>(() => FetchAll(Source(handler), Search(".NET")));
    }

    [Fact]
    public async Task Ba_queries_each_keyword()
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json(StubHttpHandler.Fixture("ba-search-empty.json")));

        await FetchAll(Source(handler), Search(".NET", "C#"));

        Assert.Equal([".NET", "C#"], handler.Requests.Select(r => Query(r, "was")));
    }
}
