namespace JobRadar.Core.Fetching;

public interface IJobQueue
{
    Task EnqueueAsync(JobPosting job, CancellationToken ct);
}
