using JobRadar.Core;
using JobRadar.Core.Fetching;
using JobRadar.Core.Processing;
using JobRadar.Data;
using JobRadar.Functions.Alerts;
using JobRadar.Functions.Queueing;
using JobRadar.Sources.Arbeitnow;
using JobRadar.Sources.Ba;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace JobRadar.Functions;

public static class RadarServiceCollectionExtensions
{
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
        services.Configure<TelegramOptions>(configuration.GetSection("Telegram"));

        services.AddSingleton(TimeProvider.System);

        services.AddHttpClient<BaJobsucheSource>((sp, http) => http.BaseAddress = sp.GetRequiredService<IOptions<BaJobsucheOptions>>().Value.BaseAddress);
        services.AddHttpClient<ArbeitnowSource>((sp, http) => http.BaseAddress = sp.GetRequiredService<IOptions<ArbeitnowOptions>>().Value.BaseAddress);
        services.AddTransient<IJobSource>(sp => sp.GetRequiredService<BaJobsucheSource>());
        services.AddTransient<IJobSource>(sp => sp.GetRequiredService<ArbeitnowSource>());

        // The bot token is part of the request path, so this client must not log request URIs.
        services.AddHttpClient<TelegramAlertSender>().RemoveAllLoggers();
        services.AddTransient<LoggingAlertSender>();
        services.AddTransient<IAlertSender>(sp => sp.GetRequiredService<IOptions<TelegramOptions>>().Value.IsConfigured
            ? sp.GetRequiredService<TelegramAlertSender>()
            : sp.GetRequiredService<LoggingAlertSender>());

        services.AddSingleton(sp => new JobScorer(sp.GetRequiredService<IOptions<FilterOptions>>().Value));
        services.AddScoped<IJobRepository, EfJobRepository>();
        services.AddSingleton<IJobQueue, StorageJobQueue>();
        services.AddScoped<JobProcessor>();
        services.AddScoped<FetchCoordinator>();
        return services;
    }
}
