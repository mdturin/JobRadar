using JobRadar.Core.Processing;
using Microsoft.Extensions.Logging;

namespace JobRadar.Functions.Alerts;

/// <summary>Writes alerts to the log. Used when Telegram is not configured, e.g. a fresh clone.</summary>
public sealed partial class LoggingAlertSender(ILogger<LoggingAlertSender> log) : IAlertSender
{
    public Task SendAsync(JobAlert alert, CancellationToken ct)
    {
        LogAlert(alert.Score, alert.Title, alert.Company, alert.Url);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Job alert (score {Score}): {Title} at {Company} {Url}")]
    private partial void LogAlert(int score, string title, string company, Uri url);
}
