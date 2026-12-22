namespace JobRadar.Core.Processing;

/// <summary>Hands matching jobs, with their full text, to another system. The radar itself stores no descriptions.</summary>
public interface IJobFeed
{
    /// <summary>May be called more than once for the same job, so the receiver must ignore repeats.</summary>
    Task PublishAsync(FoundJob job, CancellationToken ct);
}
