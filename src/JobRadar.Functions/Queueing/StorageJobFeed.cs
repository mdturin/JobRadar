using System.Text.Json;
using Azure.Storage.Queues;
using JobRadar.Core.Processing;

namespace JobRadar.Functions.Queueing;

/// <summary>Publishes matching jobs to the <c>found-jobs</c> Storage queue as plain JSON.</summary>
public sealed class StorageJobFeed(QueueServiceClient client) : IJobFeed
{
    /// <summary>The receiver may be offline for longer than the default seven days.</summary>
    private static readonly TimeSpan NeverExpires = TimeSpan.FromSeconds(-1);

    private readonly QueueClient _queue = client.GetQueueClient(QueueNames.FoundJobs);

    public async Task PublishAsync(FoundJob job, CancellationToken ct)
    {
        await _queue.CreateIfNotExistsAsync(cancellationToken: ct);
        await _queue.SendMessageAsync(JsonSerializer.Serialize(job, StorageJobQueue.Json), timeToLive: NeverExpires, cancellationToken: ct);
    }
}
