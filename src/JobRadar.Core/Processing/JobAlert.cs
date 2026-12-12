namespace JobRadar.Core.Processing;

public sealed record JobAlert(string Title, string Company, string? City, bool IsRemote, int Score, IReadOnlyList<string> Reasons, Uri Url);
