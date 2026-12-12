using JobRadar.Core.Processing;

namespace JobRadar.Core.Tests.Fakes;

public sealed class InMemoryJobRepository : IJobRepository
{
    private readonly List<StoredJob> _rows = [];

    public IReadOnlyList<StoredJob> Rows => _rows;

    public Func<NewJob, Exception?>? FailAdd { get; set; }

    public Task<bool> ExistsAsync(string source, string sourceId, CancellationToken ct) =>
        Task.FromResult(_rows.Any(r => r.Source == source && r.SourceId == sourceId));

    public Task<StoredJob?> FindAsync(string source, string sourceId, CancellationToken ct) =>
        Task.FromResult(_rows.FirstOrDefault(r => r.Source == source && r.SourceId == sourceId));

    public Task<StoredJob?> FindPrimaryByFingerprintAsync(string fingerprint, CancellationToken ct) =>
        Task.FromResult(_rows.FirstOrDefault(r => r.Fingerprint == fingerprint && r.DuplicateOfId is null));

    public Task<StoredJob> AddAsync(NewJob job, CancellationToken ct)
    {
        if (FailAdd?.Invoke(job) is { } error)
        {
            throw error;
        }

        if (_rows.Any(r => r.Source == job.Posting.Source && r.SourceId == job.Posting.SourceId))
        {
            throw new DuplicateJobException(job.Posting.Source, job.Posting.SourceId);
        }

        var row = new StoredJob(_rows.Count + 1, job.Posting.Source, job.Posting.SourceId, job.Fingerprint, job.Match.IsMatch, job.DuplicateOfId, null);
        _rows.Add(row);
        return Task.FromResult(row);
    }

    public Task MarkAlertedAsync(long id, DateTimeOffset at, CancellationToken ct)
    {
        var index = _rows.FindIndex(r => r.Id == id);
        _rows[index] = _rows[index] with { AlertedAt = at };
        return Task.CompletedTask;
    }
}
