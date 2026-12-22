namespace JobRadar.Data;

public sealed class JobEntity
{
    public long Id { get; set; }
    public string Source { get; set; } = string.Empty;
    public string SourceId { get; set; } = string.Empty;
    public string Fingerprint { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Company { get; set; } = string.Empty;
    public string? City { get; set; }
    public string? Country { get; set; }
    public bool IsRemote { get; set; }
    public string Url { get; set; } = string.Empty;
    public DateOnly? PostedOn { get; set; }
    public DateTimeOffset FirstSeenAt { get; set; }
    public int Score { get; set; }
    public bool IsMatch { get; set; }
    public bool IsEnglishFriendly { get; set; }
    public long? DuplicateOfId { get; set; }
    public JobEntity? DuplicateOf { get; set; }
    public DateTimeOffset? AlertedAt { get; set; }
    public List<JobSkillEntity> Skills { get; set; } = [];
}
