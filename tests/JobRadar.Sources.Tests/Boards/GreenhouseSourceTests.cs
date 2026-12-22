using JobRadar.Core;
using JobRadar.Sources.Boards;
using static JobRadar.Sources.Tests.Boards.BoardTestHelper;

namespace JobRadar.Sources.Tests.Boards;

public class GreenhouseSourceTests
{
    private static string Job(string location = "London, UK", string title = "Senior .NET Engineer", string content = "text", int id = 7) =>
        $$"""
        {"id":{{id}},"title":"{{title}}","company_name":"Example Ltd ","location":{"name":"{{location}}"},"first_published":"2026-11-11T23:47:21-05:00","updated_at":"2026-12-01T00:00:00-05:00","absolute_url":"https://example.com/jobs/{{id}}","content":"{{content}}"}
        """;

    private static (GreenhouseSource Source, StubHttpHandler Handler) Source(params string[] jobs)
    {
        var handler = new StubHttpHandler(_ => StubHttpHandler.Json($$"""{"jobs":[{{string.Join(',', jobs)}}]}"""));
        return (new GreenhouseSource(new HttpClient(handler), "example", Countries), handler);
    }

    [Fact]
    public async Task Maps_fields_and_decodes_the_encoded_html()
    {
        var (source, handler) = Source(Job(content: "&lt;p&gt;We use C# &amp;amp; Azure.&lt;/p&gt;&lt;p&gt;Join us&lt;/p&gt;"));

        var job = Assert.Single(await FetchAll(source));

        Assert.Equal(
            new JobPosting(
                "greenhouse", "7", "Senior .NET Engineer", "Example Ltd", "London, UK", "GB", false,
                "We use C# & Azure.\nJoin us", new DateOnly(2026, 11, 12), new Uri("https://example.com/jobs/7")),
            job);
        Assert.Equal("https://boards-api.greenhouse.io/v1/boards/example/jobs?content=true", Assert.Single(handler.Requests).RequestUri!.AbsoluteUri);
        Assert.Equal("greenhouse:example", source.Name);
    }

    [Fact]
    public async Task Keeps_wanted_and_unknown_countries_only()
    {
        var (source, _) = Source(
            Job("Chicago, Illinois, United States", id: 1),
            Job("Dublin, Ireland; Stockholm, Sweden", id: 2),
            Job("Remote", id: 3));

        var jobs = await FetchAll(source);

        Assert.Equal(["2", "3"], jobs.Select(j => j.SourceId));
        Assert.Equal("SE", jobs[0].Country);
        Assert.Equal("Stockholm, Sweden", jobs[0].City);
        Assert.Null(jobs[1].Country);
        Assert.True(jobs[1].IsRemote);
    }

    [Fact]
    public async Task Drops_jobs_without_a_keyword()
    {
        var (source, _) = Source(Job(title: "Account Executive"));

        Assert.Empty(await FetchAll(source));
    }

    [Fact]
    public async Task A_missing_board_throws_so_the_run_reports_it()
    {
        var handler = new StubHttpHandler(_ => new HttpResponseMessage(System.Net.HttpStatusCode.NotFound));

        await Assert.ThrowsAsync<HttpRequestException>(() => FetchAll(new GreenhouseSource(new HttpClient(handler), "gone", Countries)));
    }
}
