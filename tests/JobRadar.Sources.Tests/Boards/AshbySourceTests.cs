using JobRadar.Core;
using JobRadar.Sources.Boards;
using static JobRadar.Sources.Tests.Boards.BoardTestHelper;

namespace JobRadar.Sources.Tests.Boards;

public class AshbySourceTests
{
    private const string London = """{"postalAddress":{"addressLocality":"London","addressCountry":"United Kingdom"}}""";
    private const string Paris = """{"postalAddress":{"addressLocality":"Paris","addressCountry":"France"}}""";

    private static string Job(string address = London, string secondary = "[]", string workplaceType = "\"Hybrid\"", string isListed = "true") =>
        $$"""
        {"id":"a-1","title":"Backend Engineer","location":"Office","secondaryLocations":{{secondary}},"publishedAt":"2026-11-25T09:18:14.984+00:00","isListed":{{isListed}},"isRemote":true,"workplaceType":{{workplaceType}},"address":{{address}},"jobUrl":"https://jobs.ashbyhq.com/example/a-1","descriptionPlain":"We write C#."}
        """;

    private static AshbySource Source(string job) =>
        new(new HttpClient(new StubHttpHandler(_ => StubHttpHandler.Json($$"""{"jobs":[{{job}}],"apiVersion":"1"}"""))), "example", Countries);

    [Fact]
    public async Task Maps_fields_and_does_not_call_a_hybrid_job_remote()
    {
        var job = Assert.Single(await FetchAll(Source(Job())));

        Assert.Equal(
            new JobPosting(
                "ashby", "a-1", "Backend Engineer", "example", "London", "GB", false,
                "We write C#.", new DateOnly(2026, 11, 25), new Uri("https://jobs.ashbyhq.com/example/a-1")),
            job);
    }

    [Theory]
    [InlineData("\"Remote\"")]
    [InlineData("null")]
    public async Task Remote_comes_from_the_workplace_type_then_the_flag(string workplaceType)
    {
        Assert.True(Assert.Single(await FetchAll(Source(Job(workplaceType: workplaceType)))).IsRemote);
    }

    [Fact]
    public async Task A_wanted_secondary_location_is_used()
    {
        var job = Assert.Single(await FetchAll(Source(Job(Paris, $$"""[{"location":"London","address":{{London}}}]"""))));

        Assert.Equal("London", job.City);
        Assert.Equal("GB", job.Country);
    }

    [Fact]
    public async Task Unwanted_countries_and_unlisted_jobs_are_dropped()
    {
        Assert.Empty(await FetchAll(Source(Job(Paris))));
        Assert.Empty(await FetchAll(Source(Job(isListed: "false"))));
    }
}
