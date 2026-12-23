using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Azure.Storage.Queues;
using JobRadar.Core;
using JobRadar.Core.Processing;
using JobRadar.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JobRadar.IntegrationTests;

/// <summary>
/// Runs the whole AppHost (SQL Server, Azurite, migrations, Functions) and drives it through the queue.
/// Needs Docker and Azure Functions Core Tools. Never calls the real job APIs: the timer is pushed to 1 January.
/// </summary>
public class PipelineTests
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan PipelineTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan AlertLogGrace = TimeSpan.FromSeconds(5);
    private static readonly JsonSerializerOptions QueueJson = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Queue_message_flows_to_database_and_duplicates_alert_once()
    {
        var ct = TestContext.Current.CancellationToken;
        var appHostEntryPoint = Assembly.Load("JobRadar.AppHost").EntryPoint!.DeclaringType!;
        var builder = await DistributedApplicationTestingBuilder.CreateAsync(
            appHostEntryPoint,
            // Empty Telegram values override any AppHost user-secrets, so a test run never messages a real chat.
            ["Radar:FetchSchedule=0 0 0 1 1 *", "Radar:UseDataVolume=false", "Telegram:BotToken=", "Telegram:ChatId=", "Sources:Boards:Greenhouse:0=example", "Radar:Feed:Enabled=true"],
            ct);
        await using var app = await builder.BuildAsync(ct);

        using var startup = CancellationTokenSource.CreateLinkedTokenSource(ct);
        startup.CancelAfter(StartupTimeout);
        await app.StartAsync(startup.Token);
        await app.ResourceNotifications.WaitForResourceAsync("functions", KnownResourceStates.Running, startup.Token);

        // The company list is set on the AppHost and must reach the Functions app.
        Assert.True(app.ResourceNotifications.TryGetCurrentState("functions", out var state));
        Assert.Contains(state.Snapshot.EnvironmentVariables, v => v is { Name: "Sources__Boards__Greenhouse__0", Value: "example" });

        var run = Guid.NewGuid().ToString("N")[..8];
        var matchA = new JobPosting("ba", $"e2e-{run}-a", "Senior .NET Developer (English, Azure)", $"E2E {run} GmbH", "Berlin", CountryCodes.Germany, false, null, new DateOnly(2026, 12, 12), new Uri($"https://example.com/{run}/a"));
        var nonMatchB = new JobPosting("ba", $"e2e-{run}-b", "Java Developer", $"E2E {run} GmbH", "Berlin", CountryCodes.Germany, false, null, new DateOnly(2026, 12, 12), new Uri($"https://example.com/{run}/b"));

        // LoggingAlertSender writes one "Job alert" line per alert; count the ones for this run.
        var alertLines = new ConcurrentQueue<string>();
        using var watching = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var functions = app.Services.GetRequiredService<DistributedApplicationModel>().Resources.Single(r => r.Name == "functions");
        var watch = WatchAlertsAsync(app.Services.GetRequiredService<ResourceLoggerService>(), functions, run, alertLines, watching.Token);

        var queue = new QueueClient(await app.GetConnectionStringAsync("queues", ct), "raw-jobs");
        await queue.CreateIfNotExistsAsync(cancellationToken: ct);
        foreach (var job in new[] { matchA, matchA, nonMatchB })
        {
            await queue.SendMessageAsync(JsonSerializer.Serialize(job, QueueJson), ct);
        }

        var options = new DbContextOptionsBuilder<JobRadarDbContext>().UseSqlServer(await app.GetConnectionStringAsync("jobradar", ct)).Options;
        var rows = await PollAsync(options, run, expected: 2, ct);

        await Task.Delay(AlertLogGrace, ct);
        await watching.CancelAsync();
        await watch;

        Assert.Equal(2, rows.Count);
        var a = Assert.Single(rows, r => r.SourceId == matchA.SourceId);
        Assert.True(a.IsMatch);
        Assert.NotNull(a.AlertedAt);
        var b = Assert.Single(rows, r => r.SourceId == nonMatchB.SourceId);
        Assert.False(b.IsMatch);
        Assert.Null(b.AlertedAt);
        Assert.Single(alertLines);

        var foundJobs = new QueueClient(await app.GetConnectionStringAsync("queues", ct), "found-jobs");
        var messages = (await foundJobs.ReceiveMessagesAsync(maxMessages: 10, cancellationToken: ct)).Value;
        // Two copies of the match may be processed at the same moment; both may be published, never the other job.
        Assert.NotEmpty(messages);
        Assert.All(messages, m => Assert.Equal(matchA, JsonSerializer.Deserialize<FoundJob>(m.MessageText, QueueJson)!.Posting));
    }

    private static async Task WatchAlertsAsync(ResourceLoggerService logs, IResource resource, string run, ConcurrentQueue<string> alertLines, CancellationToken ct)
    {
        try
        {
            await foreach (var batch in logs.WatchAsync(resource).WithCancellation(ct))
            {
                foreach (var line in batch.Where(l => l.Content.Contains("Job alert", StringComparison.Ordinal) && l.Content.Contains(run, StringComparison.Ordinal)))
                {
                    alertLines.Enqueue(line.Content);
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
    }

    private static async Task<List<JobEntity>> PollAsync(DbContextOptions<JobRadarDbContext> options, string run, int expected, CancellationToken ct)
    {
        var deadline = DateTimeOffset.UtcNow + PipelineTimeout;
        List<JobEntity> rows = [];
        while (DateTimeOffset.UtcNow < deadline)
        {
            await using var db = new JobRadarDbContext(options);
            rows = await db.Jobs.AsNoTracking().Where(j => j.SourceId.StartsWith($"e2e-{run}-")).ToListAsync(ct);
            var matchAlerted = rows.Any(r => r.IsMatch && r.AlertedAt is not null);
            if (rows.Count >= expected && matchAlerted)
            {
                // Give a late duplicate the chance to show up as a third row before asserting.
                await Task.Delay(TimeSpan.FromSeconds(3), ct);
                await using var again = new JobRadarDbContext(options);
                return await again.Jobs.AsNoTracking().Where(j => j.SourceId.StartsWith($"e2e-{run}-")).ToListAsync(ct);
            }

            await Task.Delay(TimeSpan.FromSeconds(1), ct);
        }

        return rows;
    }
}
