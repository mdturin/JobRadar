using JobRadar.Core;
using JobRadar.Core.Fetching;
using JobRadar.Core.Processing;
using JobRadar.Data;
using JobRadar.Functions.Alerts;
using JobRadar.Functions.Queueing;
using JobRadar.Sources.Arbeitnow;
using JobRadar.Sources.Ba;
using JobRadar.Sources.Boards;
using JobRadar.Sources.JobTech;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace JobRadar.Functions;

public static class RadarServiceCollectionExtensions
{
    private const string BoardsHttpClient = "company-boards";
    private const string UserAgent = "JobRadar/0.1";

    /// <summary>
    /// Registers options, sources, the pipeline and the alert sender. The DbContext and the QueueServiceClient
    /// come from the Aspire client integrations in Program.cs.
    /// </summary>
    public static IServiceCollection AddRadar(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<FilterOptions>(configuration.GetSection("Radar:Filters"));
        services.Configure<SearchOptions>(configuration.GetSection("Radar:Search"));
        services.Configure<BaJobsucheOptions>(configuration.GetSection("Sources:Ba"));
        services.Configure<ArbeitnowOptions>(configuration.GetSection("Sources:Arbeitnow"));
        services.Configure<JobTechOptions>(configuration.GetSection("Sources:JobTech"));
        services.Configure<TelegramOptions>(configuration.GetSection("Telegram"));

        services.AddSingleton(TimeProvider.System);

        services.AddHttpClient<BaJobsucheSource>((sp, http) => http.BaseAddress = sp.GetRequiredService<IOptions<BaJobsucheOptions>>().Value.BaseAddress);
        services.AddHttpClient<ArbeitnowSource>((sp, http) => http.BaseAddress = sp.GetRequiredService<IOptions<ArbeitnowOptions>>().Value.BaseAddress);
        services.AddHttpClient<JobTechSource>((sp, http) =>
        {
            http.BaseAddress = sp.GetRequiredService<IOptions<JobTechOptions>>().Value.BaseAddress;
            http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        });
        services.AddTransient<IJobSource>(sp => sp.GetRequiredService<BaJobsucheSource>());
        services.AddTransient<IJobSource>(sp => sp.GetRequiredService<ArbeitnowSource>());
        services.AddTransient<IJobSource>(sp => sp.GetRequiredService<JobTechSource>());
        services.AddCompanyBoards(configuration.GetSection("Sources:Boards").Get<BoardOptions>() ?? new BoardOptions());

        // The bot token is part of the request path, so this client must not log request URIs.
        services.AddHttpClient<TelegramAlertSender>().RemoveAllLoggers();
        services.AddTransient<LoggingAlertSender>();
        services.AddTransient<IAlertSender>(sp => sp.GetRequiredService<IOptions<TelegramOptions>>().Value.IsConfigured
            ? sp.GetRequiredService<TelegramAlertSender>()
            : sp.GetRequiredService<LoggingAlertSender>());

        services.AddSingleton(sp => new JobScorer(sp.GetRequiredService<IOptions<FilterOptions>>().Value));
        services.AddScoped<IJobRepository, EfJobRepository>();
        services.AddSingleton<IJobQueue, StorageJobQueue>();
        if (configuration.GetValue("Radar:Feed:Enabled", defaultValue: false))
        {
            services.AddSingleton<IJobFeed, StorageJobFeed>();
        }
        else
        {
            services.AddSingleton<IJobFeed, NullJobFeed>();
        }

        services.AddScoped<JobProcessor>();
        services.AddScoped<FetchCoordinator>();
        return services;
    }

    /// <summary>Registers one source per company, so a board that fails never stops the others.</summary>
    private static void AddCompanyBoards(this IServiceCollection services, BoardOptions boards)
    {
        services.AddHttpClient(BoardsHttpClient, http => http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent));

        AddEach(boards.SmartRecruiters, (sp, http, company) => new SmartRecruitersSource(http, company, boards.Countries, sp.GetRequiredService<TimeProvider>()));
        AddEach(boards.Greenhouse, (_, http, board) => new GreenhouseSource(http, board, boards.Countries));
        AddEach(boards.Ashby, (_, http, board) => new AshbySource(http, board, boards.Countries));
        AddEach(boards.Teamtailor, (_, http, host) => new TeamtailorSource(http, host, boards.Countries));

        void AddEach(IEnumerable<string> companies, Func<IServiceProvider, HttpClient, string, IJobSource> create)
        {
            foreach (var company in companies.Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim()).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                services.AddTransient(sp => create(sp, sp.GetRequiredService<IHttpClientFactory>().CreateClient(BoardsHttpClient), company));
            }
        }
    }
}
