using Microsoft.EntityFrameworkCore;

namespace JobRadar.Data;

public sealed class JobRadarDbContext(DbContextOptions<JobRadarDbContext> options) : DbContext(options)
{
    /// <summary>The connection string name shared by the AppHost and every service.</summary>
    public const string ConnectionName = "jobradar";

    public DbSet<JobEntity> Jobs => Set<JobEntity>();

    public DbSet<JobSkillEntity> JobSkills => Set<JobSkillEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<JobEntity>(job =>
        {
            job.ToTable("Jobs");
            job.HasKey(j => j.Id);
            job.Property(j => j.Source).HasMaxLength(32).IsRequired();
            job.Property(j => j.SourceId).HasMaxLength(128).IsRequired();
            job.Property(j => j.Fingerprint).HasMaxLength(64).IsFixedLength().IsUnicode(false).IsRequired();
            job.Property(j => j.Title).HasMaxLength(400).IsRequired();
            job.Property(j => j.Company).HasMaxLength(300).IsRequired();
            job.Property(j => j.City).HasMaxLength(200);
            job.Property(j => j.Country).HasMaxLength(2).IsFixedLength().IsUnicode(false);
            job.Property(j => j.Url).HasMaxLength(1000).IsRequired();
            job.HasOne(j => j.DuplicateOf).WithMany().HasForeignKey(j => j.DuplicateOfId).OnDelete(DeleteBehavior.NoAction);
            job.HasMany(j => j.Skills).WithOne().HasForeignKey(s => s.JobId).OnDelete(DeleteBehavior.Cascade);
            job.HasIndex(j => new { j.Source, j.SourceId }).IsUnique();
            // One primary per fingerprint: two workers racing on the same job cannot both become primary (and both alert).
            job.HasIndex(j => j.Fingerprint).IsUnique().HasFilter("[DuplicateOfId] IS NULL");
            job.HasIndex(j => j.FirstSeenAt);
        });

        modelBuilder.Entity<JobSkillEntity>(skill =>
        {
            skill.ToTable("JobSkills");
            skill.HasKey(s => new { s.JobId, s.Skill });
            skill.Property(s => s.Skill).HasMaxLength(64);
        });
    }
}
