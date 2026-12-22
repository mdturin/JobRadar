using System.Text.Json;
using JobRadar.Core;
using JobRadar.Functions.Queueing;

namespace JobRadar.Functions.Tests;

public class JobPostingJsonTests
{
    [Fact]
    public void JobPosting_json_round_trips()
    {
        var job = new JobPosting("ba", "12265-1-S", "Senior .NET Developer (m/w/d)", "ACME GmbH", "Berlin", CountryCodes.Germany, true, "C# & Azure", new DateOnly(2026, 12, 11), new Uri("https://example.com/1"));

        var json = JsonSerializer.Serialize(job, StorageJobQueue.Json);
        var back = JsonSerializer.Deserialize<JobPosting>(json, StorageJobQueue.Json);

        Assert.Equal(job, back);
        Assert.Contains("\"sourceId\":\"12265-1-S\"", json);
        Assert.Contains("\"country\":\"DE\"", json);
    }

    [Fact]
    public void QueueNames_raw_jobs()
    {
        Assert.Equal("raw-jobs", QueueNames.RawJobs);
    }
}
