namespace JobRadar.Sources.Ba;

/// <summary>Settings for the BA Jobsuche source, bound from <c>Sources:Ba</c>.</summary>
public sealed class BaJobsucheOptions
{
    public Uri BaseAddress { get; set; } = new("https://rest.arbeitsagentur.de/jobboerse/jobsuche-service/");

    public int PageSize { get; set; } = 100;

    /// <summary>Pause between two requests, to stay polite to an unofficial API.</summary>
    public TimeSpan PageDelay { get; set; } = TimeSpan.FromSeconds(1);
}
