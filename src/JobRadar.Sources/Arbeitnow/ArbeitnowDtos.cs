using System.Text.Json.Serialization;

namespace JobRadar.Sources.Arbeitnow;

// Shapes of the Arbeitnow job board API (recorded 12 Dec 2026, see docs/spike-notes.md).

internal sealed record ArbeitnowPage(List<ArbeitnowJob>? Data, ArbeitnowLinks? Links);

internal sealed record ArbeitnowLinks(string? Next);

internal sealed record ArbeitnowJob(
    string? Slug,
    [property: JsonPropertyName("company_name")] string? CompanyName,
    string? Title,
    string? Description,
    bool Remote,
    string? Url,
    List<string>? Tags,
    string? Location,
    [property: JsonPropertyName("created_at")] long CreatedAt);
