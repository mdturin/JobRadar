using System.Text.Json;
using Azure.Storage.Queues;
using JobRadar.Core;
using JobRadar.Core.Fetching;

namespace JobRadar.Functions.Queueing;

/// <summary>Puts jobs on the <c>raw-jobs</c> Storage queue as plain JSON (host.json sets messageEncoding to none).</summary>
public sealed class StorageJobQueue(QueueServiceClient client) : IJobQueue
{
    /// <summary>The queue message contract: web defaults (camelCase); a message missing a required field fails to parse.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private readonly QueueClient _queue = client.GetQueueClient(QueueNames.RawJobs);
    private readonly SemaphoreSlim _createLock = new(1, 1);
    private bool _created;

    public async Task EnqueueAsync(JobPosting job, CancellationToken ct)
    {
        await EnsureCreatedAsync(ct);
        await _queue.SendMessageAsync(JsonSerializer.Serialize(job, Json), ct);
    }

    private async Task EnsureCreatedAsync(CancellationToken ct)
    {
        if (_created)
        {
            return;
        }

        await _createLock.WaitAsync(ct);
        try
        {
            if (!_created)
            {
                await _queue.CreateIfNotExistsAsync(cancellationToken: ct);
                _created = true;
            }
        }
        finally
        {
            _createLock.Release();
        }
    }
}
