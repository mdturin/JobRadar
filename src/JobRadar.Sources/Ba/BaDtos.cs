namespace JobRadar.Sources.Ba;

// Shapes of the unofficial BA Jobsuche v6 search response (recorded 12 Dec 2026, see docs/spike-notes.md).

internal sealed record BaSearchResponse(List<BaJob>? Ergebnisliste);

internal sealed record BaJob(
    string? Referenznummer,
    string? StellenangebotsTitel,
    string? Firma,
    List<BaLocation>? Stellenlokationen,
    string? DatumErsteVeroeffentlichung,
    bool? Homeofficemoeglich);

internal sealed record BaLocation(BaAddress? Adresse);

internal sealed record BaAddress(string? Ort, string? Land);
