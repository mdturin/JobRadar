namespace JobRadar.Core.Tests;

public class KeywordMatcherTests
{
    [Theory]
    [InlineData("ASP.NET Core developer", ".NET", true)]
    [InlineData("Internet Sales Manager", ".NET", false)]
    [InlineData("C# / .NET", "C#", true)]
    [InlineData("C++ engineer", "C#", false)]
    [InlineData("Reactive systems", "React", false)]
    [InlineData("react and angular", "React", true)]
    [InlineData("Werkstudent (m/w/d)", "werkstudent", true)]
    [InlineData("Senior .NET-Entwickler", ".NET", true)]
    [InlineData("ABC# platform", "C#", false)]
    [InlineData("Java, then C#", "C#", true)]
    [InlineData("", ".NET", false)]
    public void Contains_respects_word_boundaries(string text, string keyword, bool expected)
    {
        Assert.Equal(expected, KeywordMatcher.Contains(text, keyword));
    }
}
