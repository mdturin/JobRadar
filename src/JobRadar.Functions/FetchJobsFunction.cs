using JobRadar.Core.Fetching;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace JobRadar.Functions;

/// <summary>Once a day: pull every source and enqueue the jobs not seen before.</summary>
public sealed partial class FetchJobsFunction(FetchCoordinator coordinator, IOptions<SearchOptions> search, TimeProvider time, ILogger<FetchJobsFunction> log)
{
    // Default "0 0 5 * * *" is UTC: 06:00 Berlin in winter, 07:00 in summer.
    [Function("FetchJobs")]
    public async Task RunAsync([TimerTrigger("%Radar:FetchSchedule%")] TimerInfo timer, CancellationToken ct)
    {
        var settings = search.Value;
        var since = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime).AddDays(-1);
        var results = await coordinator.RunAsync(new JobSearch(settings.Keywords, since, settings.MaxPagesPerKeyword), ct);

        foreach (var result in results)
        {
            if (result.Error is null)
            {
                LogSourceDone(result.Source, result.Fetched, result.Enqueued);
            }
            else
            {
                LogSourceFailed(result.Source, result.Fetched, result.Enqueued, result.Error);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Source {Source}: fetched {Fetched}, enqueued {Enqueued}")]
    private partial void LogSourceDone(string source, int fetched, int enqueued);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Source {Source} failed after fetched {Fetched}, enqueued {Enqueued}: {Error}")]
    private partial void LogSourceFailed(string source, int fetched, int enqueued, string error);
}
