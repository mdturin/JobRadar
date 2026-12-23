namespace JobRadar.Sources.Boards;

/// <summary>Companies whose own job boards are read, bound from <c>Sources:Boards</c>.</summary>
public sealed class BoardOptions
{
    /// <summary>ISO 3166-1 alpha-2 codes. Jobs in other countries are dropped; jobs with no known country are kept.</summary>
    public string[] Countries { get; set; } = [];

    /// <summary>Company identifiers, as in <c>jobs.smartrecruiters.com/{company}</c>.</summary>
    public string[] SmartRecruiters { get; set; } = [];

    /// <summary>Board tokens, as in <c>job-boards.greenhouse.io/{board}</c>.</summary>
    public string[] Greenhouse { get; set; } = [];

    /// <summary>Board names, as in <c>jobs.ashbyhq.com/{board}</c>.</summary>
    public string[] Ashby { get; set; } = [];

    /// <summary>Career site host names, such as <c>career.example.com</c>.</summary>
    public string[] Teamtailor { get; set; } = [];
}
