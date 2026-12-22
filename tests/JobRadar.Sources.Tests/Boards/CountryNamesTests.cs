using JobRadar.Sources.Boards;

namespace JobRadar.Sources.Tests.Boards;

public class CountryNamesTests
{
    [Theory]
    [InlineData("gb", "GB")]
    [InlineData("SE", "SE")]
    [InlineData("UK", "GB")]
    [InlineData("United Kingdom", "GB")]
    [InlineData(" the netherlands ", "NL")]
    [InlineData("Atlantis", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ToCode_reads_names_and_codes(string? country, string? expected)
    {
        Assert.Equal(expected, CountryNames.ToCode(country));
    }

    [Theory]
    [InlineData("London, UK", "GB")]
    [InlineData("London, England, United Kingdom", "GB")]
    [InlineData("Remote (Germany)", "DE")]
    [InlineData("Remote - Sweden", "SE")]
    [InlineData("Chicago, Illinois, United States", "US")]
    [InlineData("San Francisco, CA", null)]
    [InlineData("Berlin, DE", null)]
    [InlineData("Remote", null)]
    [InlineData(null, null)]
    public void FindInText_needs_a_country_name(string? location, string? expected)
    {
        Assert.Equal(expected, CountryNames.FindInText(location));
    }
}
