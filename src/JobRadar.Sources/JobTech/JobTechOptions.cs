namespace JobRadar.Sources.JobTech;

/// <summary>Settings for the JobTech JobSearch source, bound from <c>Sources:JobTech</c>.</summary>
public sealed class JobTechOptions
{
    public Uri BaseAddress { get; set; } = new("https://jobsearch.api.jobtechdev.se/");
}
