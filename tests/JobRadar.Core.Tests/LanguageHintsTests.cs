namespace JobRadar.Core.Tests;

public class LanguageHintsTests
{
    private static JobPosting Job(string title, string? description) =>
        new("test", "1", title, "ACME", "Berlin", CountryCodes.Germany, false, description, null, new Uri("https://example.com/1"));

    [Fact]
    public void English_description_is_friendly()
    {
        var job = Job("Backend Developer", "We are looking for an engineer and you will work with our team for the platform.");

        Assert.True(LanguageHints.IsEnglishFriendly(job));
    }

    [Fact]
    public void German_description_mentioning_Englischkenntnisse_is_not()
    {
        var job = Job("Softwareentwickler", "Wir suchen für unser Team einen Entwickler. Sie haben gute Englischkenntnisse und die Arbeit mit uns ist spannend.");

        Assert.False(LanguageHints.IsEnglishFriendly(job));
    }

    [Fact]
    public void Null_description_with_English_in_title_is_friendly()
    {
        Assert.True(LanguageHints.IsEnglishFriendly(Job("Backend Engineer (English speaking)", null)));
    }

    [Fact]
    public void Null_description_German_title_is_not()
    {
        Assert.False(LanguageHints.IsEnglishFriendly(Job("Softwareentwickler C# / .NET (m/w/d)", null)));
    }

    [Fact]
    public void Stopwords_count_whole_words_only()
    {
        // "Theorie", "Andere", "Forum" contain English stopwords as substrings but are German words.
        var job = Job("Entwickler", "Theorie und Andere im Forum mit der Firma.");

        Assert.False(LanguageHints.IsEnglishFriendly(job));
    }
}
