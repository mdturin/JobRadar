namespace JobRadar.Core;

/// <summary>The owner's personal filters, bound from configuration section <c>Radar:Filters</c>.</summary>
public sealed class FilterOptions
{
    public string[] Must { get; set; } = [];
    public string[] Bonus { get; set; } = [];
    public string[] Exclude { get; set; } = [];
    public string[] Cities { get; set; } = [];
    public bool AllowRemote { get; set; } = true;
    public int Threshold { get; set; } = 50;
}
