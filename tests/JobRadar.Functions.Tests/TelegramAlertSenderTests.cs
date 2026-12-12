using System.Net;
using System.Text.Json;
using JobRadar.Core.Processing;
using JobRadar.Functions.Alerts;
using Microsoft.Extensions.Options;

namespace JobRadar.Functions.Tests;

public class TelegramAlertSenderTests
{
    private const string Token = "123456:SECRET-test-token";

    private sealed class CapturingHandler(HttpStatusCode status) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent("{}") };
        }
    }

    private static TelegramAlertSender Sender(CapturingHandler handler) =>
        new(new HttpClient(handler), Options.Create(new TelegramOptions { BotToken = Token, ChatId = "42" }));

    private static JobAlert Alert(string title = "Senior .NET Developer", string? city = "Berlin") =>
        new(title, "ACME GmbH", city, false, 70, ["must: .NET", "bonus: Azure"], new Uri("https://example.com/jobs/1"));

    private static JsonElement Json(CapturingHandler handler) => JsonDocument.Parse(handler.Body!).RootElement;

    [Fact]
    public async Task Telegram_formats_message()
    {
        var handler = new CapturingHandler(HttpStatusCode.OK);

        await Sender(handler).SendAsync(Alert(), TestContext.Current.CancellationToken);

        Assert.Equal(HttpMethod.Post, handler.Request!.Method);
        Assert.Equal(new Uri($"https://api.telegram.org/bot{Token}/sendMessage"), handler.Request.RequestUri);
        var body = Json(handler);
        Assert.Equal("42", body.GetProperty("chat_id").GetString());
        Assert.Equal("HTML", body.GetProperty("parse_mode").GetString());
        Assert.True(body.GetProperty("disable_web_page_preview").GetBoolean());
        Assert.Equal(
            "<b>Senior .NET Developer</b>\nACME GmbH · Berlin\nScore 70: must: .NET, bonus: Azure\n<a href=\"https://example.com/jobs/1\">Open job</a>",
            body.GetProperty("text").GetString());
    }

    [Fact]
    public async Task Telegram_without_city_says_remote()
    {
        var handler = new CapturingHandler(HttpStatusCode.OK);

        await Sender(handler).SendAsync(Alert(city: null), TestContext.Current.CancellationToken);

        Assert.Contains("ACME GmbH · Remote", Json(handler).GetProperty("text").GetString());
    }

    [Fact]
    public async Task Telegram_EscapesHtml()
    {
        var handler = new CapturingHandler(HttpStatusCode.OK);

        await Sender(handler).SendAsync(Alert(title: "C# & <.NET>"), TestContext.Current.CancellationToken);

        Assert.Contains("C# &amp; &lt;.NET&gt;", Json(handler).GetProperty("text").GetString());
    }

    [Fact]
    public async Task Telegram_non_success_throws()
    {
        var handler = new CapturingHandler(HttpStatusCode.TooManyRequests);

        await Assert.ThrowsAsync<HttpRequestException>(() => Sender(handler).SendAsync(Alert(), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Telegram_token_not_in_exception_message()
    {
        var handler = new CapturingHandler(HttpStatusCode.Unauthorized);

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => Sender(handler).SendAsync(Alert(), TestContext.Current.CancellationToken));

        Assert.DoesNotContain(Token, ex.ToString());
        Assert.Equal(HttpStatusCode.Unauthorized, ex.StatusCode);
    }

    [Fact]
    public void Options_IsConfigured_needs_token_and_chat()
    {
        Assert.False(new TelegramOptions().IsConfigured);
        Assert.False(new TelegramOptions { BotToken = Token }.IsConfigured);
        Assert.True(new TelegramOptions { BotToken = Token, ChatId = "42" }.IsConfigured);
    }
}
