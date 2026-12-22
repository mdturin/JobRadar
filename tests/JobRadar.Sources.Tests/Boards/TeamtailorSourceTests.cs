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
}
