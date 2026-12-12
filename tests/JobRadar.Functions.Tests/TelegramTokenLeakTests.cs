using System.Collections.Concurrent;
using System.Net;
using JobRadar.Core.Processing;
using JobRadar.Functions.Alerts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace JobRadar.Functions.Tests;

public class TelegramTokenLeakTests
{
    private const string Token = "987654:LEAK-CHECK-token";

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public ConcurrentQueue<string> Messages { get; } = new();

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(this);

        public void Dispose()
        {
        }

        private sealed class CapturingLogger(CapturingLoggerProvider owner) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                owner.Messages.Enqueue(formatter(state, exception) + " " + exception);
        }
    }

    private sealed class OkHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") });
    }

    [Fact]
    public async Task Telegram_token_not_in_logs()
    {
        var capture = new CapturingLoggerProvider();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Telegram:BotToken"] = Token, ["Telegram:ChatId"] = "42" })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging(b => b.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        services.AddRadar(configuration);
        services.AddHttpClient<TelegramAlertSender>().ConfigurePrimaryHttpMessageHandler(() => new OkHandler());
        await using var provider = services.BuildServiceProvider();

        await provider.GetRequiredService<IAlertSender>().SendAsync(
            new JobAlert(".NET", "ACME", "Berlin", false, 60, [], new Uri("https://example.com/1")),
            TestContext.Current.CancellationToken);

        Assert.DoesNotContain(capture.Messages, m => m.Contains(Token, StringComparison.Ordinal));
    }

    [Fact]
    public void Telegram_requests_are_not_traced()
    {
        Assert.False(HttpTraceFilter.ShouldTrace(new HttpRequestMessage(HttpMethod.Post, $"https://api.telegram.org/bot{Token}/sendMessage")));
        Assert.True(HttpTraceFilter.ShouldTrace(new HttpRequestMessage(HttpMethod.Get, "https://rest.arbeitsagentur.de/jobboerse/jobsuche-service/pc/v6/jobs")));
    }
}
