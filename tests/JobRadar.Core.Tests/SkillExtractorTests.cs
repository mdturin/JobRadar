namespace JobRadar.Core.Tests;

public class SkillExtractorTests
{
    private static JobPosting Job(string title, string? description = null) =>
        new("test", "1", title, "ACME", "Berlin", CountryCodes.Germany, false, description, null, new Uri("https://example.com/1"));

    [Fact]
    public void Extracts_canonical_names_with_aliases()
    {
        var skills = SkillExtractor.Extract(Job("Backend Developer", "ASP.NET, EF Core, Postgres, k8s"));

        Assert.Equal(
            new HashSet<string> { "ASP.NET Core", ".NET", "Entity Framework", "PostgreSQL", "Kubernetes" },
            skills.ToHashSet());
    }

    [Fact]
    public void Title_and_description_both_count()
    {
        var skills = SkillExtractor.Extract(Job("C# Developer", "We use Azure and MSSQL."));

        Assert.Equal(new HashSet<string> { "C#", "Azure", "SQL Server" }, skills.ToHashSet());
    }

    [Fact]
    public void No_false_positive_for_reactive_or_internet()
    {
        var skills = SkillExtractor.Extract(Job("Reactive Internet Sales", null));

        Assert.Empty(skills);
    }

    [Fact]
    public void Known_lists_each_canonical_name_once()
    {
        Assert.Equal(18, SkillExtractor.Known.Count);
        Assert.Equal(SkillExtractor.Known.Count, SkillExtractor.Known.Distinct().Count());
    }
}
