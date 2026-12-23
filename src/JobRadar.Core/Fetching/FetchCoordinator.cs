using JobRadar.Core.Processing;
using Microsoft.Extensions.Logging;

namespace JobRadar.Core.Fetching;

/// <summary>Pulls every source and enqueues jobs not seen before. One failing source never stops the others.</summary>
public sealed partial class FetchCoordinator(IEnumerable<IJobSource> sources, IJobRepository repo, IJobQueue queue, ILogger<FetchCoordinator> log)
{
    public async Task<IReadOnlyList<SourceRunResult>> RunAsync(JobSearch search, CancellationToken ct)
    {
        var results = new List<SourceRunResult>();
        foreach (var source in sources)
        {
            results.Add(await RunSourceAsync(source, search, ct));
        }

        return results;
    }

    private async Task<SourceRunResult> RunSourceAsync(IJobSource source, JobSearch search, CancellationToken ct)
    {
        var seen = new HashSet<(string, string)>();
        var fetched = 0;
        var enqueued = 0;
        try
        {
            await foreach (var job in source.FetchAsync(search, ct))
            {
                fetched++;
                if (!seen.Add((job.Source, job.SourceId)) || await repo.ExistsAsync(job.Source, job.SourceId, ct))
                {
                    continue;
                }

                await queue.EnqueueAsync(job, ct);
                enqueued++;
            }
        }
        catch (Exception ex) when (!ct.IsCancellationRequested) // A timeout inside a source is an OperationCanceledException too.
        {
            LogSourceFailed(source.Name, ex);
            return new SourceRunResult(source.Name, fetched, enqueued, ex.Message);
        }

        return new SourceRunResult(source.Name, fetched, enqueued, null);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Source {Source} failed")]
    private partial void LogSourceFailed(string source, Exception exception);
}
