namespace JobRadar.Core.Fetching;

public sealed record JobSearch(IReadOnlyList<string> Keywords, DateOnly Since, int MaxPagesPerKeyword);
