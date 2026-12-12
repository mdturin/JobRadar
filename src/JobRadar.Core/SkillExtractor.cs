namespace JobRadar.Core;

/// <summary>Finds well-known skills in a job and returns their canonical names.</summary>
public static class SkillExtractor
{
    private static readonly (string Canonical, string[] Aliases)[] Skills =
    [
        ("C#", ["C#"]),
        (".NET", [".NET", "dotnet"]),
        ("ASP.NET Core", ["ASP.NET Core", "ASP.NET"]),
        ("Entity Framework", ["Entity Framework", "EF Core"]),
        ("Blazor", ["Blazor"]),
        ("Azure", ["Azure"]),
        ("AWS", ["AWS"]),
        ("Docker", ["Docker"]),
        ("Kubernetes", ["Kubernetes", "K8s"]),
        ("Angular", ["Angular"]),
        ("React", ["React"]),
        ("TypeScript", ["TypeScript"]),
        ("SQL Server", ["SQL Server", "MSSQL"]),
        ("PostgreSQL", ["PostgreSQL", "Postgres"]),
        ("MongoDB", ["MongoDB"]),
        ("Microservices", ["Microservices", "Microservice"]),
        ("Kafka", ["Kafka"]),
        ("RabbitMQ", ["RabbitMQ"]),
    ];

    public static IReadOnlyList<string> Known { get; } = [.. Skills.Select(s => s.Canonical)];

    public static IReadOnlySet<string> Extract(JobPosting job)
    {
        var text = job.Title + "\n" + job.Description;
        return Skills
            .Where(s => s.Aliases.Any(alias => KeywordMatcher.Contains(text, alias)))
            .Select(s => s.Canonical)
            .ToHashSet(StringComparer.Ordinal);
    }
}
