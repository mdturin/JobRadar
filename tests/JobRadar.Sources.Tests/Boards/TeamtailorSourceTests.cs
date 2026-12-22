using JobRadar.Core;
using JobRadar.Sources.Boards;
using static JobRadar.Sources.Tests.Boards.BoardTestHelper;

namespace JobRadar.Sources.Tests.Boards;

public class TeamtailorSourceTests
{
    private static string Item(string country = "SE", string extra = "") =>
        $$"""
        {"id":"t-1","title":"Software Developer","url":"https://career.example.com/jobs/1-software-developer","date_published":"2026-11-10T14:33:04+01:00","content_html":"<p>C# and Angular</p>","_jobposting":{"@type":"JobPosting","hiringOrganization":{"name":"Example AB"},{{extra}}"jobLocation":[{"@type":"Place","address":{"addressLocality":"Borås","addressCountry":"{{country}}"} }]} }
        """;

    private static (TeamtailorSource Source, StubHttpHandler Handler) Source(string item)
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json($$"""{"title":"Example","items":[{{item}}]}"""));
        return (new TeamtailorSource(new HttpClient(handler), "career.example.com", Countries), handler);
    }

    [Fact]
    public async Task Maps_fields()
    {
        var (source, handler) = Source(Item());

        var job = Assert.Single(await FetchAll(source));

        Assert.Equal(
            new JobPosting(
                "teamtailor", "t-1", "Software Developer", "Example AB", "Borås", "SE", false,
                "C# and Angular", new DateOnly(2026, 11, 10), new Uri("https://career.example.com/jobs/1-software-developer")),
            job);
        Assert.Equal("https://career.example.com/jobs.json", Assert.Single(handler.Requests).RequestUri!.AbsoluteUri);
    }

    [Fact]
    public async Task Telecommute_is_remote()
    {
        var (source, _) = Source(Item(extra: "\"jobLocationType\":\"TELECOMMUTE\","));

        Assert.True(Assert.Single(await FetchAll(source)).IsRemote);
    }

    [Fact]
    public async Task Unwanted_country_is_dropped()
    {
        var (source, _) = Source(Item("IN"));

        Assert.Empty(await FetchAll(source));
    }

    [Theory]
    [InlineData("https://career.example.com/jobs.json?page=2", 2)]
    [InlineData("https://other.example.com/jobs.json?page=2", 1)]
    [InlineData("http://career.example.com/jobs.json?page=2", 1)]
    public async Task The_next_page_is_followed_on_the_same_site_only(string next, int expectedRequests)
    {
        var handler = new StubHttpHandler(request => StubHttpHandler.Json(
            request.RequestUri!.Query.Length == 0 ? $$"""{"items":[],"next_url":"{{next}}"}""" : $$"""{"items":[{{Item()}}]}"""));

        var jobs = await FetchAll(new TeamtailorSource(new HttpClient(handler), "career.example.com", Countries));

        Assert.Equal(expectedRequests, handler.Requests.Count);
        Assert.Equal(expectedRequests - 1, jobs.Count);
    }

    [Fact]
    public async Task Values_longer_than_the_database_columns_are_cut()
    {
        var (source, _) = Source(Item().Replace("Borås", new string('b', 300), StringComparison.Ordinal).Replace("Software Developer", new string('t', 500), StringComparison.Ordinal));

        var job = Assert.Single(await FetchAll(source));

        Assert.Equal((400, 200), (job.Title.Length, job.City!.Length));
    }

    [Fact]
    public async Task A_link_too_long_to_store_drops_the_job()
    {
        var (source, _) = Source(Item().Replace("1-software-developer", new string('u', 1000), StringComparison.Ordinal));

        Assert.Empty(await FetchAll(source));
    }
}
