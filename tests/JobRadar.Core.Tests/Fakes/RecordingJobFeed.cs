using JobRadar.Core.Processing;

namespace JobRadar.Core.Tests.Fakes;

public sealed class RecordingJobFeed : IJobFeed
{
    public List<FoundJob> Published { get; } = [];

    public bool Fail { get; set; }

    public Task PublishAsync(FoundJob job, CancellationToken ct)
    {
        if (Fail)
        {
            throw new InvalidOperationException("Feed is down.");
        }

        Published.Add(job);
        return Task.CompletedTask;
    }
}
