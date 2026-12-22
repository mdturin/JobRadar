using JobRadar.Core;
using JobRadar.Core.Fetching;

namespace JobRadar.Sources.Tests.Boards;

internal static class BoardTestHelper
{
    public static readonly string[] Countries = ["DE", "NL", "GB", "SE"];

    public static readonly JobSearch Search = new([".NET", "C#"], new DateOnly(2026, 12, 22), 5);

    public static async Task<List<JobPosting>> FetchAll(IJobSource source, JobSearch? search = null)
    {
        var jobs = new List<JobPosting>();
        await foreach (var job in source.FetchAsync(search ?? Search, CancellationToken.None))
        {
            jobs.Add(job);
        }

        return jobs;
    }
}
