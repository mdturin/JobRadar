using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace JobRadar.Data;

/// <summary>Used only by <c>dotnet ef</c> to build the model; it never opens a connection.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<JobRadarDbContext>
{
    public JobRadarDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<JobRadarDbContext>().UseSqlServer("Server=design-time;Database=jobradar").Options);
}
