namespace JobRadar.Functions.Alerts;

/// <summary>Telegram bot settings, bound from <c>Telegram</c>. Kept in user-secrets or app settings, never in the repo.</summary>
public sealed class TelegramOptions
{
    public string? BotToken { get; set; }

    public string? ChatId { get; set; }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(BotToken) && !string.IsNullOrWhiteSpace(ChatId);
}
