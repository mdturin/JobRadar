using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace JobRadar.Data.Tests;

public class JobCountryMigrationTests(SqlServerFixture sql) : IClassFixture<SqlServerFixture>
{
    private const string MigrationBeforeCountry = "UniquePrimaryFingerprint";

    [Fact]
    public async Task Rows_stored_before_the_country_column_become_german()
    {
        var ct = TestContext.Current.CancellationToken;
        var connection = new SqlConnectionStringBuilder(sql.ConnectionString) { InitialCatalog = "jobradar_country_migration" }.ConnectionString;
        await using var db = new JobRadarDbContext(new DbContextOptionsBuilder<JobRadarDbContext>().UseSqlServer(connection).Options);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(MigrationBeforeCountry, ct);
        await db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO Jobs (Source, SourceId, Fingerprint, Title, Company, IsRemote, Url, FirstSeenAt, Score, IsMatch, IsEnglishFriendly)
            VALUES ('ba', 'old-1', REPLICATE('a', 64), '.NET Developer', 'ACME', 0, 'https://example.com/1', SYSDATETIMEOFFSET(), 50, 1, 0)
            """,
            ct);

        await migrator.MigrateAsync(cancellationToken: ct);

        Assert.Equal("DE", (await db.Jobs.SingleAsync(ct)).Country);
    }
}
