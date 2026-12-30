namespace BestSecret.Configuration.Global;

/// <summary>Read from TG__BOT__API__TOKEN and TG__CHAT__ID. Order alerts are off while either is blank.</summary>
public sealed record TelegramConfiguration(string? BotToken, string? ChatId)
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(BotToken) && !string.IsNullOrWhiteSpace(ChatId);

    // The generated text would print the token.
    public override string ToString() => $"{nameof(TelegramConfiguration)} {{ IsConfigured = {IsConfigured} }}";
}
