using JobRadar.Core;
using JobRadar.Core.Fetching;
using JobRadar.Core.Processing;
using JobRadar.Functions.Alerts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace JobRadar.Functions.Tests;

public class ServiceRegistrationTests
{
    private static ServiceProvider Build(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection().AddLogging();
        services.AddRadar(configuration);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void Without_telegram_config_alerts_go_to_the_log()
    {
        using var provider = Build([]);

        Assert.IsType<LoggingAlertSender>(provider.GetRequiredService<IAlertSender>());
    }

    [Fact]
    public void With_telegram_config_alerts_go_to_telegram()
    {
        using var provider = Build(new() { ["Telegram:BotToken"] = "1:x", ["Telegram:ChatId"] = "42" });

        Assert.IsType<TelegramAlertSender>(provider.GetRequiredService<IAlertSender>());
    }

    [Fact]
    public void Public_job_sources_are_registered()
    {
        using var provider = Build([]);

        Assert.Equal(["ba", "arbeitnow", "jobtech"], provider.GetServices<IJobSource>().Select(s => s.Name));
    }

    [Fact]
    public void Each_configured_company_board_is_its_own_source()
    {
        using var provider = Build(new()
        {
            ["Sources:Boards:SmartRecruiters:0"] = "Example1",
            ["Sources:Boards:Greenhouse:0"] = "example2",
            ["Sources:Boards:Greenhouse:1"] = " ",
            ["Sources:Boards:Greenhouse:2"] = "EXAMPLE2",
            ["Sources:Boards:Ashby:0"] = "example3",
            ["Sources:Boards:Teamtailor:0"] = "career.example.com",
        });

        Assert.Equal(
            ["ba", "arbeitnow", "jobtech", "smartrecruiters:Example1", "greenhouse:example2", "ashby:example3", "teamtailor:career.example.com"],
            provider.GetServices<IJobSource>().Select(s => s.Name));
    }

    [Fact]
    public void Feed_is_off_by_default()
    {
        using var provider = Build([]);

        Assert.IsType<NullJobFeed>(provider.GetRequiredService<IJobFeed>());
    }

    [Fact]
    public void Scorer_uses_configured_filters()
    {
        using var provider = Build(new() { ["Radar:Filters:Must:0"] = "Rust", ["Radar:Filters:Threshold"] = "50" });
        var job = new JobPosting("ba", "1", "Rust Engineer", "ACME", "Berlin", CountryCodes.Germany, false, null, null, new Uri("https://example.com/1"));

        Assert.True(provider.GetRequiredService<JobScorer>().Score(job).IsMatch);
    }

    [Fact]
    public void Search_options_bind_keywords_and_pages()
    {
        using var provider = Build(new() { ["Radar:Search:Keywords:0"] = "C#", ["Radar:Search:MaxPagesPerKeyword"] = "2" });

        var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<SearchOptions>>().Value;

        Assert.Equal(["C#"], options.Keywords);
        Assert.Equal(2, options.MaxPagesPerKeyword);
    }
}
