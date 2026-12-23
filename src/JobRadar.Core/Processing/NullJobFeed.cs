namespace JobRadar.Core.Processing;

/// <summary>Used when nothing listens to the feed.</summary>
public sealed class NullJobFeed : IJobFeed
{
    public Task PublishAsync(FoundJob job, CancellationToken ct) => Task.CompletedTask;
}
