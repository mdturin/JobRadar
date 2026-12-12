using JobRadar.Data;
using Microsoft.EntityFrameworkCore;

namespace JobRadar.MigrationService;

/// <summary>Applies pending EF Core migrations, then stops the host so the services waiting on it can start.</summary>
public sealed partial class Worker(IServiceProvider services, IHostApplicationLifetime lifetime, ILogger<Worker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<JobRadarDbContext>();
            await db.Database.MigrateAsync(stoppingToken);
            LogMigrated();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogFailed(ex);
            Environment.ExitCode = 1;
        }

        lifetime.StopApplication();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Database migrations applied")]
    private partial void LogMigrated();

    [LoggerMessage(Level = LogLevel.Error, Message = "Database migration failed")]
    private partial void LogFailed(Exception exception);
}
