namespace JobRadar.Core.Tests;

public class JobFingerprintTests
{
    [Theory]
    [InlineData("Senior .NET Developer (w/m/d)")]
    [InlineData("Senior .NET Developer (all genders)")]
    [InlineData("Senior .NET Developer (gn)")]
    [InlineData("Senior .NET Developer m/w/d")]
    [InlineData("  senior   .net developer  ")]
    public void Same_job_with_gender_tag_variants_has_same_fingerprint(string variant)
    {
        var reference = JobFingerprint.Compute("ACME", "Senior .NET Developer (m/w/d)", "Berlin");

        Assert.Equal(reference, JobFingerprint.Compute("ACME", variant, "Berlin"));
    }

    [Theory]
    [InlineData("ACME GmbH")]
    [InlineData("Acme GmbH & Co. KG")]
    [InlineData("ACME AG")]
    [InlineData("ACME SE")]
    public void Legal_form_is_ignored(string company)
    {
        var reference = JobFingerprint.Compute("ACME", "Backend Developer", "Berlin");

        Assert.Equal(reference, JobFingerprint.Compute(company, "Backend Developer", "Berlin"));
    }

    [Fact]
    public void Different_city_gives_different_fingerprint()
    {
        Assert.NotEqual(
            JobFingerprint.Compute("ACME", "Backend Developer", "Berlin"),
            JobFingerprint.Compute("ACME", "Backend Developer", "Hamburg"));
    }

    [Fact]
    public void Different_title_gives_different_fingerprint()
    {
        Assert.NotEqual(
            JobFingerprint.Compute("ACME", "Backend Developer", "Berlin"),
            JobFingerprint.Compute("ACME", "Frontend Developer", "Berlin"));
    }

    [Theory]
    [InlineData("München (Bayern)")]
    [InlineData("München, Bayern")]
    [InlineData("münchen")]
    [InlineData("München/Garching")]
    public void City_suffix_is_ignored(string city)
    {
        var reference = JobFingerprint.Compute("ACME", "Backend Developer", "München");

        Assert.Equal(reference, JobFingerprint.Compute("ACME", "Backend Developer", city));
    }

    [Fact]
    public void Missing_city_is_allowed()
    {
        Assert.Equal(
            JobFingerprint.Compute("ACME", "Backend Developer", null),
            JobFingerprint.Compute("ACME", "Backend Developer", "  "));
    }

    [Fact]
    public void Fingerprint_is_64_lowercase_hex()
    {
        var fp = JobFingerprint.Compute("ACME", "Backend Developer", "Berlin");

        Assert.Matches("^[0-9a-f]{64}$", fp);
    }

    [Theory]
    [InlineData("Senior .NET Developer (m/w/d)", "senior .net developer")]
    [InlineData("Entwickler (w/m/div)", "entwickler")]
    [InlineData("C# Developer (m|w|d) Remote", "c# developer remote")]
    public void NormalizeTitle_removes_gender_tags(string title, string expected)
    {
        Assert.Equal(expected, TextNormalizer.NormalizeTitle(title));
    }

    [Theory]
    [InlineData("FERCHAU GmbH", "ferchau")]
    [InlineData("Example Software GmbH & Co. KG", "example software")]
    [InlineData("Foo UG (haftungsbeschränkt)", "foo")]
    [InlineData("Bar Inc.", "bar")]
    public void NormalizeCompany_strips_legal_form(string company, string expected)
    {
        Assert.Equal(expected, TextNormalizer.NormalizeCompany(company));
    }
}
