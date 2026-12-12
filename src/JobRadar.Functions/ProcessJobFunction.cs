using System.Text.Json;
using JobRadar.Core;
using JobRadar.Core.Processing;
using JobRadar.Functions.Queueing;
using Microsoft.Azure.Functions.Worker;

namespace JobRadar.Functions;

/// <summary>One queue message = one job: dedupe, score, store, alert. A malformed message throws and ends in raw-jobs-poison.</summary>
public sealed class ProcessJobFunction(JobProcessor processor)
{
    [Function("ProcessJob")]
    public Task RunAsync([QueueTrigger(QueueNames.RawJobs, Connection = "queues")] string message, CancellationToken ct) =>
        processor.ProcessAsync(Parse(message), ct);

    public static JobPosting Parse(string message) =>
        JsonSerializer.Deserialize<JobPosting>(message, StorageJobQueue.Json)
        ?? throw new JsonException("Queue message is JSON null.");
}
