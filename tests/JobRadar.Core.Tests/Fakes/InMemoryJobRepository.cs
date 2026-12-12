using JobRadar.Core.Processing;

namespace JobRadar.Core.Tests.Fakes;

public sealed class InMemoryJobRepository : IJobRepository
{
    private readonly List<StoredJob> _rows = [];

    public IReadOnlyList<StoredJob> Rows => _rows;

    public Func<NewJob, Exception?>? FailAdd { get; set; }

    /// <summary>Inserts a row as if another worker had written it.</summary>
    public StoredJob Seed(string source, string sourceId, string fingerprint, bool isMatch)
    {
        var row = new StoredJob(_rows.Count + 1, source, sourceId, fingerprint, isMatch, null, null);
        _rows.Add(row);
        return row;
    }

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

        if (job.DuplicateOfId is null && _rows.Any(r => r.Fingerprint == job.Fingerprint && r.DuplicateOfId is null))
        {
            throw new DuplicateFingerprintException(job.Fingerprint);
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
