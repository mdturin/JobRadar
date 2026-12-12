namespace JobRadar.Functions;

/// <summary>What the daily fetch asks the sources for, bound from <c>Radar:Search</c>.</summary>
public sealed class SearchOptions
{
    public string[] Keywords { get; set; } = [];

    public int MaxPagesPerKeyword { get; set; } = 5;
}
