using JobRadar.Core.Processing;

namespace JobRadar.Core.Tests.Fakes;

public sealed class RecordingAlertSender : IAlertSender
{
    public List<JobAlert> Sent { get; } = [];

    public bool Fail { get; set; }

    public Task SendAsync(JobAlert alert, CancellationToken ct)
    {
        if (Fail)
        {
            throw new HttpRequestException("telegram down");
        }

        Sent.Add(alert);
        return Task.CompletedTask;
    }
}
