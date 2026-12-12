using JobRadar.Core.Fetching;

namespace JobRadar.Core.Tests.Fakes;

public sealed class RecordingJobQueue : IJobQueue
{
    public List<JobPosting> Enqueued { get; } = [];

    public Task EnqueueAsync(JobPosting job, CancellationToken ct)
    {
        Enqueued.Add(job);
        return Task.CompletedTask;
    }
}
