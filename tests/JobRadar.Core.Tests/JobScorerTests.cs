namespace JobRadar.Core.Tests;

public class JobScorerTests
{
    private static readonly FilterOptions Options = new()
    {
        Must = [".NET", "C#"],
        Bonus = ["English", "Azure"],
        Exclude = ["Werkstudent"],
        Cities = ["Berlin"],
        Threshold = 60,
    };

    private static JobPosting Job(string title, string? city = "Berlin", bool remote = false, string? description = null) =>
        new("test", "1", title, "ACME", city, CountryCodes.Germany, remote, description, null, new Uri("https://example.com/1"));

    [Fact]
    public void Excluded_keyword_wins()
    {
        var result = new JobScorer(Options).Score(Job("Werkstudent .NET"));

        Assert.False(result.IsMatch);
        Assert.Equal(0, result.Score);
        Assert.Equal(["excluded: Werkstudent"], result.Reasons);
    }

    [Fact]
    public void Exclude_applies_to_the_title_only()
    {
        // "vergleichbare Ausbildung" is a standard requirement line in senior German postings, not a job type.
        var scorer = new JobScorer(new FilterOptions { Must = [".NET"], Exclude = ["Ausbildung", "Werkstudent"], Threshold = 50 });

        var senior = scorer.Score(Job("Senior .NET Developer", description: "Studium der Informatik oder vergleichbare Ausbildung"));
        var trainee = scorer.Score(Job("Ausbildung Fachinformatiker .NET"));

        Assert.True(senior.IsMatch);
        Assert.False(trainee.IsMatch);
    }

    [Fact]
    public void No_must_keyword_is_not_a_match()
    {
        var result = new JobScorer(Options).Score(Job("Java Developer"));

        Assert.False(result.IsMatch);
        Assert.Equal(0, result.Score);
        Assert.Equal(["no must keyword"], result.Reasons);
    }

    [Fact]
    public void Wrong_city_is_not_a_match()
    {
        var result = new JobScorer(Options).Score(Job(".NET Developer", city: "Hamburg"));

        Assert.False(result.IsMatch);
        Assert.Equal(0, result.Score);
        Assert.Equal(["location: Hamburg"], result.Reasons);
    }

    [Fact]
    public void Remote_passes_location_when_allowed()
    {
        var result = new JobScorer(Options).Score(Job(".NET Developer", city: "Hamburg", remote: true, description: "English team"));

        Assert.True(result.IsMatch);
        Assert.Contains("remote", result.Reasons);
    }

    [Fact]
    public void Remote_fails_location_when_not_allowed()
    {
        var options = new FilterOptions { Must = [".NET"], Cities = ["Berlin"], AllowRemote = false, Threshold = 50 };

        var result = new JobScorer(options).Score(Job(".NET Developer", city: "Hamburg", remote: true));

        Assert.False(result.IsMatch);
    }

    [Fact]
    public void Must_only_scores_50_and_misses_threshold()
    {
        var result = new JobScorer(Options).Score(Job(".NET Developer"));

        Assert.Equal(50, result.Score);
        Assert.False(result.IsMatch);
    }

    [Fact]
    public void Each_distinct_bonus_adds_10()
    {
        var result = new JobScorer(Options).Score(Job(".NET Developer", description: "English speaking team on Azure. English again."));

        Assert.Equal(70, result.Score);
        Assert.True(result.IsMatch);
        Assert.Contains("must: .NET", result.Reasons);
        Assert.Contains("bonus: English", result.Reasons);
        Assert.Contains("bonus: Azure", result.Reasons);
        Assert.Contains("location: Berlin", result.Reasons);
    }

    [Fact]
    public void Score_is_capped_at_100()
    {
        var options = new FilterOptions { Must = [".NET"], Bonus = ["a1", "a2", "a3", "a4", "a5", "a6"], Threshold = 60 };

        var result = new JobScorer(options).Score(Job(".NET a1 a2 a3 a4 a5 a6"));

        Assert.Equal(100, result.Score);
    }

    [Fact]
    public void City_match_ignores_case_and_suffix()
    {
        var result = new JobScorer(Options).Score(Job(".NET Developer", city: "berlin (Mitte)", description: "Azure"));

        Assert.True(result.IsMatch);
    }

    [Fact]
    public void Empty_cities_allows_any_location()
    {
        var options = new FilterOptions { Must = [".NET"], Threshold = 50 };

        var result = new JobScorer(options).Score(Job(".NET Developer", city: "Leipzig"));

        Assert.True(result.IsMatch);
        Assert.Equal(50, result.Score);
    }
}
