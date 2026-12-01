using System.Text.Json.Serialization;

namespace JobFinder.Infrastructure.Telegram;

public sealed record TelegramMessage(string Html, InlineKeyboard? Keyboard = null);

public sealed record InlineKeyboard([property: JsonPropertyName("inline_keyboard")] IReadOnlyList<IReadOnlyList<InlineButton>> Rows)
{
    // Telegram removes a message's buttons only when it receives an empty keyboard, not a missing one.
    public static readonly InlineKeyboard None = new([]);
}

// Telegram requires exactly one of url and callback_data.
public sealed record InlineButton(
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("url"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Url = null,
    [property: JsonPropertyName("callback_data"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? CallbackData = null)
{
    public static InlineButton Link(string text, string url) => new(text, Url: url);

    // Telegram limits callback data to 64 bytes.
    public static InlineButton Action(string text, string data) => new(text, CallbackData: data);
}

// Telegram's HTML parse mode only needs these four characters escaped.
public static class TelegramHtml
{
    public static string Escape(string text) => text
        .Replace("&", "&amp;")
        .Replace("<", "&lt;")
        .Replace(">", "&gt;")
        .Replace("\"", "&quot;");
}
