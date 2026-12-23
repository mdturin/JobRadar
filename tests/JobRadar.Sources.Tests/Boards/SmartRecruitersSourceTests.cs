using System.Net;
using System.Web;
using JobRadar.Core;
using JobRadar.Core.Fetching;
using JobRadar.Sources.Boards;
using static JobRadar.Sources.Tests.Boards.BoardTestHelper;

namespace JobRadar.Sources.Tests.Boards;

public class SmartRecruitersSourceTests
{
    private static string Summary(string id, string country = "gb") =>
        $$"""{"id":"{{id}}","name":"Senior Engineer","location":{"city":"London","country":"{{country}}","remote":false} }""";

    private static string Detail(string id) =>
        $$"""
        {"id":"{{id}}","name":"Senior Engineer","company":{"name":"Example Ltd"},"location":{"city":"London","country":"gb","remote":false},"releasedDate":"2026-12-14T15:45:25.144Z","postingUrl":"https://jobs.smartrecruiters.com/Example/{{id}}","jobAd":{"sections":{"companyDescription":{"text":"<p>About us</p>"},"jobDescription":{"text":"<p>C# work</p>"},"qualifications":{"text":"<ul><li>.NET</li></ul>"} } } }
        """;

    private static StubHttpHandler Handler(string summaries, Func<string, HttpResponseMessage>? detail = null) =>
        new(request =>
        {
            var last = request.RequestUri!.Segments[^1];
            return last == "postings"
                ? StubHttpHandler.Json($$"""{"content":[{{summaries}}]}""")
                : detail?.Invoke(last) ?? StubHttpHandler.Json(Detail(last));
        });

    private static SmartRecruitersSource Source(StubHttpHandler handler) => new(new HttpClient(handler), "Example", Countries, TimeProvider.System);

    [Fact]
    public async Task Reads_the_full_text_from_the_detail_request()
    {
        var handler = Handler(Summary("1"));

        var job = Assert.Single(await FetchAll(Source(handler)));

        Assert.Equal(
            new JobPosting(
                "smartrecruiters", "1", "Senior Engineer", "Example Ltd", "London", "GB", false,
                "C# work\n.NET\nAbout us", new DateOnly(2026, 12, 14), new Uri("https://jobs.smartrecruiters.com/Example/1")),
            job);
    }

    [Fact]
    public async Task A_job_found_by_two_keywords_is_read_once()
    {
        var handler = Handler(Summary("1"));

        await FetchAll(Source(handler));

        Assert.Equal([".NET", "C#"], handler.Requests.Select(r => HttpUtility.ParseQueryString(r.RequestUri!.Query)["q"]).OfType<string>());
        Assert.Single(handler.Requests, r => r.RequestUri!.AbsolutePath.EndsWith("/postings/1", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Unwanted_countries_cost_no_detail_request()
    {
        var handler = Handler(Summary("1", "br"));

        Assert.Empty(await FetchAll(Source(handler)));
        Assert.All(handler.Requests, r => Assert.EndsWith("/postings", r.RequestUri!.AbsolutePath, StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_job_closed_during_the_run_is_skipped()
    {
        var handler = Handler($"{Summary("gone")},{Summary("2")}", id => id == "gone" ? new HttpResponseMessage(HttpStatusCode.NotFound) : StubHttpHandler.Json(Detail(id)));

        Assert.Equal(["2"], (await FetchAll(Source(handler))).Select(j => j.SourceId));
    }

    [Fact]
    public async Task Full_pages_are_followed_past_the_search_limit_but_not_for_ever()
    {
        var fullPage = string.Join(',', Enumerable.Range(1, 100).Select(i => Summary(i.ToString(System.Globalization.CultureInfo.InvariantCulture), "br")));
        var handler = Handler(fullPage);

        await FetchAll(Source(handler), new JobSearch([".NET"], new DateOnly(2026, 12, 22), 2));

        Assert.Equal(50, handler.Requests.Count);
        Assert.Equal("4900", HttpUtility.ParseQueryString(handler.Requests[^1].RequestUri!.Query)["offset"]);
    }

    [Fact]
    public async Task A_broken_posting_is_reported_after_the_others_were_read()
    {
        var handler = Handler($"{Summary("1")},{Summary("2")}", id => id == "1" ? new HttpResponseMessage(HttpStatusCode.InternalServerError) : StubHttpHandler.Json(Detail(id)));
        var jobs = new List<JobPosting>();

        var error = await Assert.ThrowsAsync<HttpRequestException>(async () =>
        {
            await foreach (var job in Source(handler).FetchAsync(Search, CancellationToken.None))
            {
                jobs.Add(job);
            }
        });

        Assert.Equal("2", Assert.Single(jobs).SourceId);
        Assert.Contains("1 postings", error.Message, StringComparison.Ordinal);
    }
}
