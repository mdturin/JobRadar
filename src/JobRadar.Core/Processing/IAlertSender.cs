namespace JobRadar.Core.Processing;

public interface IAlertSender
{
    Task SendAsync(JobAlert alert, CancellationToken ct);
}
