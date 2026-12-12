namespace JobRadar.Core.Processing;

public interface IJobRepository
{
    Task<bool> ExistsAsync(string source, string sourceId, CancellationToken ct);

    Task<StoredJob?> FindAsync(string source, string sourceId, CancellationToken ct);

    /// <summary>Finds the primary job (one with no <see cref="StoredJob.DuplicateOfId"/>) with this fingerprint.</summary>
    Task<StoredJob?> FindPrimaryByFingerprintAsync(string fingerprint, CancellationToken ct);

    /// <exception cref="DuplicateJobException">The source and source id are already stored.</exception>
    Task<StoredJob> AddAsync(NewJob job, CancellationToken ct);

    Task MarkAlertedAsync(long id, DateTimeOffset at, CancellationToken ct);
}
