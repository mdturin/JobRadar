namespace JobRadar.Core.Fetching;

public sealed record SourceRunResult(string Source, int Fetched, int Enqueued, string? Error);
