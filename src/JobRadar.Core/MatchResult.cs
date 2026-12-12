namespace JobRadar.Core;

public sealed record MatchResult(bool IsMatch, int Score, IReadOnlyList<string> Reasons);
