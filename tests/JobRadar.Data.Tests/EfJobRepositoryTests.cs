using JobRadar.Core;
using JobRadar.Core.Processing;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;

namespace JobRadar.Data.Tests;

public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public string ConnectionString { get; private set; } = string.Empty;

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync();
        ConnectionString = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_container.GetConnectionString())
        {
            InitialCatalog = "jobradar",
        }.ConnectionString;
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
    }

    public JobRadarDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<JobRadarDbContext>().UseSqlServer(ConnectionString).Options);

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();
}

public class EfJobRepositoryTests(SqlServerFixture sql) : IClassFixture<SqlServerFixture>
{
    private static readonly DateTimeOffset SeenAt = new(2026, 12, 13, 5, 0, 0, TimeSpan.Zero);

    private static NewJob NewJob(string sourceId, string fingerprint, long? duplicateOf = null, bool isMatch = true) =>
        new(
            new JobPosting("ba", sourceId, "Senior .NET Developer", "ACME GmbH", "Berlin", CountryCodes.Germany, true, "ignored", new DateOnly(2026, 12, 12), new Uri($"https://example.com/{sourceId}")),
            fingerprint,
            new MatchResult(isMatch, 70, ["must: .NET"]),
            true,
            new HashSet<string> { "C#", ".NET" },
            duplicateOf,
            SeenAt);

    private static string Unique() => Guid.NewGuid().ToString("N");

    [Fact]
    public async Task Add_then_find_round_trips_fields_and_skills()
    {
        var id = Unique();
        await using (var db = sql.CreateContext())
        {
            var added = await new EfJobRepository(db).AddAsync(NewJob(id, new string('a', 64)), CancellationToken.None);
            Assert.True(added.Id > 0);
        }

        await using var read = sql.CreateContext();
        var found = await new EfJobRepository(read).FindAsync("ba", id, CancellationToken.None);
        Assert.NotNull(found);
        Assert.Equal(new StoredJob(found.Id, "ba", id, new string('a', 64), true, null, null), found);

        var entity = await read.Jobs.SingleAsync(j => j.SourceId == id, TestContext.Current.CancellationToken);
        Assert.Equal("Senior .NET Developer", entity.Title);
        Assert.Equal("ACME GmbH", entity.Company);
        Assert.Equal("Berlin", entity.City);
        Assert.Equal(CountryCodes.Germany, entity.Country);
        Assert.True(entity.IsRemote);
        Assert.Equal(new DateOnly(2026, 12, 12), entity.PostedOn);
        Assert.Equal(SeenAt, entity.FirstSeenAt);
        Assert.Equal(70, entity.Score);
        Assert.True(entity.IsEnglishFriendly);
        Assert.Equal(["C#", ".NET"], read.JobSkills.Where(s => s.JobId == entity.Id).Select(s => s.Skill).OrderBy(s => s.Length).ToList());
    }

    [Fact]
    public async Task Add_same_source_and_id_twice_throws_DuplicateJobException()
    {
        var id = Unique();
        await using (var db = sql.CreateContext())
        {
            await new EfJobRepository(db).AddAsync(NewJob(id, new string('b', 64)), CancellationToken.None);
        }

        await using var second = sql.CreateContext();
        var ex = await Assert.ThrowsAsync<DuplicateJobException>(() => new EfJobRepository(second).AddAsync(NewJob(id, new string('b', 64)), CancellationToken.None));
        Assert.Equal(id, ex.SourceId);
    }

    [Fact]
    public async Task FindPrimaryByFingerprint_ignores_duplicates()
    {
        var fingerprint = Unique() + Unique();
        long primaryId;
        await using (var db = sql.CreateContext())
        {
            var repo = new EfJobRepository(db);
            primaryId = (await repo.AddAsync(NewJob(Unique(), fingerprint), CancellationToken.None)).Id;
            await repo.AddAsync(NewJob(Unique(), fingerprint, duplicateOf: primaryId), CancellationToken.None);
        }

        await using var read = sql.CreateContext();
        var primary = await new EfJobRepository(read).FindPrimaryByFingerprintAsync(fingerprint, CancellationToken.None);

        Assert.NotNull(primary);
        Assert.Equal(primaryId, primary.Id);
        Assert.Null(primary.DuplicateOfId);
    }

    [Fact]
    public async Task FindPrimaryByFingerprint_returns_null_when_absent()
    {
        await using var db = sql.CreateContext();

        Assert.Null(await new EfJobRepository(db).FindPrimaryByFingerprintAsync(new string('z', 64), CancellationToken.None));
    }

    [Fact]
    public async Task MarkAlerted_sets_AlertedAt()
    {
        var id = Unique();
        long jobId;
        await using (var db = sql.CreateContext())
        {
            var repo = new EfJobRepository(db);
            jobId = (await repo.AddAsync(NewJob(id, new string('c', 64)), CancellationToken.None)).Id;
            await repo.MarkAlertedAsync(jobId, SeenAt.AddMinutes(1), CancellationToken.None);
        }

        await using var read = sql.CreateContext();
        Assert.Equal(SeenAt.AddMinutes(1), (await new EfJobRepository(read).FindAsync("ba", id, CancellationToken.None))!.AlertedAt);
    }

    [Fact]
    public async Task Exists_reflects_rows()
    {
        var id = Unique();
        await using var db = sql.CreateContext();
        var repo = new EfJobRepository(db);

        Assert.False(await repo.ExistsAsync("ba", id, CancellationToken.None));
        await repo.AddAsync(NewJob(id, new string('d', 64)), CancellationToken.None);
        Assert.True(await repo.ExistsAsync("ba", id, CancellationToken.None));
    }
    [Fact]
    public async Task Second_primary_with_same_fingerprint_throws_DuplicateFingerprintException()
    {
        var fingerprint = Unique() + Unique();
        await using (var db = sql.CreateContext())
        {
            await new EfJobRepository(db).AddAsync(NewJob(Unique(), fingerprint), CancellationToken.None);
        }

        await using var second = sql.CreateContext();
        var ex = await Assert.ThrowsAsync<DuplicateFingerprintException>(() => new EfJobRepository(second).AddAsync(NewJob(Unique(), fingerprint), CancellationToken.None));
        Assert.Equal(fingerprint, ex.Fingerprint);
    }
}
