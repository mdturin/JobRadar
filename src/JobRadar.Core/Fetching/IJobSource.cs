namespace JobRadar.Core.Fetching;

public interface IJobSource
{
    string Name { get; }

    IAsyncEnumerable<JobPosting> FetchAsync(JobSearch search, CancellationToken ct);
}
