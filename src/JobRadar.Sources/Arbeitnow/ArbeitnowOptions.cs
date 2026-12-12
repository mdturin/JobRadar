namespace JobRadar.Sources.Arbeitnow;

/// <summary>Settings for the Arbeitnow source, bound from <c>Sources:Arbeitnow</c>.</summary>
public sealed class ArbeitnowOptions
{
    public Uri BaseAddress { get; set; } = new("https://www.arbeitnow.com/");
}
