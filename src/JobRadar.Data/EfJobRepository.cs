using JobRadar.Core.Processing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace JobRadar.Data;

public sealed class EfJobRepository(JobRadarDbContext db) : IJobRepository
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;
    private const string PrimaryFingerprintIndex = "IX_Jobs_Fingerprint";

    public Task<bool> ExistsAsync(string source, string sourceId, CancellationToken ct) =>
        db.Jobs.AnyAsync(j => j.Source == source && j.SourceId == sourceId, ct);

    public Task<StoredJob?> FindAsync(string source, string sourceId, CancellationToken ct) =>
        db.Jobs.AsNoTracking()
            .Where(j => j.Source == source && j.SourceId == sourceId)
            .Select(j => new StoredJob(j.Id, j.Source, j.SourceId, j.Fingerprint, j.IsMatch, j.DuplicateOfId, j.AlertedAt))
            .FirstOrDefaultAsync(ct);

    public Task<StoredJob?> FindPrimaryByFingerprintAsync(string fingerprint, CancellationToken ct) =>
        db.Jobs.AsNoTracking()
            .Where(j => j.Fingerprint == fingerprint && j.DuplicateOfId == null)
            .OrderBy(j => j.Id)
            .Select(j => new StoredJob(j.Id, j.Source, j.SourceId, j.Fingerprint, j.IsMatch, j.DuplicateOfId, j.AlertedAt))
            .FirstOrDefaultAsync(ct);

    public async Task<StoredJob> AddAsync(NewJob job, CancellationToken ct)
    {
        var entity = ToEntity(job);
        db.Jobs.Add(entity);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation } sql)
        {
            db.ChangeTracker.Clear();
            // SQL Server reports one violated index; the same (Source, SourceId) arriving twice can surface as the fingerprint
            // index, so the source-id check wins.
            var isSameSourceJob = await ExistsAsync(job.Posting.Source, job.Posting.SourceId, ct);
            if (!isSameSourceJob && sql.Message.Contains(PrimaryFingerprintIndex, StringComparison.Ordinal))
            {
                throw new DuplicateFingerprintException(job.Fingerprint);
            }

            throw new DuplicateJobException(job.Posting.Source, job.Posting.SourceId);
        }

        var stored = new StoredJob(entity.Id, entity.Source, entity.SourceId, entity.Fingerprint, entity.IsMatch, entity.DuplicateOfId, entity.AlertedAt);
        db.ChangeTracker.Clear();
        return stored;
    }

    public async Task MarkAlertedAsync(long id, DateTimeOffset at, CancellationToken ct) =>
        await db.Jobs.Where(j => j.Id == id).ExecuteUpdateAsync(s => s.SetProperty(j => j.AlertedAt, at), ct);

    private static JobEntity ToEntity(NewJob job) => new()
    {
        Source = job.Posting.Source,
        SourceId = job.Posting.SourceId,
        Fingerprint = job.Fingerprint,
        Title = job.Posting.Title,
        Company = job.Posting.Company,
        City = job.Posting.City,
        Country = job.Posting.Country,
        IsRemote = job.Posting.IsRemote,
        Url = job.Posting.Url.AbsoluteUri,
        PostedOn = job.Posting.PostedOn,
        FirstSeenAt = job.FirstSeenAt,
        Score = job.Match.Score,
        IsMatch = job.Match.IsMatch,
        IsEnglishFriendly = job.IsEnglishFriendly,
        DuplicateOfId = job.DuplicateOfId,
        Skills = job.Skills.Select(s => new JobSkillEntity { Skill = s }).ToList(),
    };
}
