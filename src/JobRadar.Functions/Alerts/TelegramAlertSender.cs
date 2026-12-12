using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using JobRadar.Core.Processing;
using Microsoft.Extensions.Options;

namespace JobRadar.Functions.Alerts;

/// <summary>Sends one job alert as a Telegram bot message.</summary>
public sealed class TelegramAlertSender(HttpClient http, IOptions<TelegramOptions> options) : IAlertSender
{
    public async Task SendAsync(JobAlert alert, CancellationToken ct)
    {
        var settings = options.Value;
        var message = new TelegramMessage(settings.ChatId!, Format(alert), "HTML", true);

        // The token is part of the URL, so the error below is built by hand and never echoes the request URI.
        using var response = await http.PostAsJsonAsync(new Uri($"https://api.telegram.org/bot{settings.BotToken}/sendMessage"), message, ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Telegram sendMessage failed with status {(int)response.StatusCode}.", null, response.StatusCode);
        }
    }

    internal static string Format(JobAlert alert)
    {
        string[] lines =
        [
            $"<b>{WebUtility.HtmlEncode(alert.Title)}</b>",
            $"{WebUtility.HtmlEncode(alert.Company)} · {WebUtility.HtmlEncode(alert.City ?? "Remote")}",
            $"Score {alert.Score}: {WebUtility.HtmlEncode(string.Join(", ", alert.Reasons))}",
            $"<a href=\"{WebUtility.HtmlEncode(alert.Url.AbsoluteUri)}\">Open job</a>",
        ];
        return string.Join('\n', lines);
    }

    private sealed record TelegramMessage(
        [property: JsonPropertyName("chat_id")] string ChatId,
        [property: JsonPropertyName("text")] string Text,
        [property: JsonPropertyName("parse_mode")] string ParseMode,
        [property: JsonPropertyName("disable_web_page_preview")] bool DisableWebPagePreview);
}
