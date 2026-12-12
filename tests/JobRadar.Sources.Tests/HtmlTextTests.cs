namespace JobRadar.Sources.Tests;

public class HtmlTextTests
{
    [Fact]
    public void HtmlText_strips_tags_and_decodes_entities()
    {
        Assert.Equal("C# & .NET\nAzure", HtmlText.ToPlainText("<p>C# &amp; .NET</p><br>Azure"));
    }

    [Fact]
    public void HtmlText_collapses_whitespace_and_blank_lines()
    {
        Assert.Equal("Your role\nWe are hiring", HtmlText.ToPlainText("<h2><strong>Your  role</strong></h2>\n\n<p style=\"x\">We are\n   hiring</p><p></p>"));
    }

    [Fact]
    public void HtmlText_null_is_empty()
    {
        Assert.Equal(string.Empty, HtmlText.ToPlainText(null));
    }
}
