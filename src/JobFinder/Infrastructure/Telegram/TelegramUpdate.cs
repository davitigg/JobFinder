using System.Text.Json.Serialization;

namespace JobFinder.Infrastructure.Telegram;

// The parts of Telegram's Update object that JobFinder reads.
public sealed record TelegramUpdate(
    [property: JsonPropertyName("update_id")] long UpdateId,
    [property: JsonPropertyName("message")] IncomingMessage? Message,
    [property: JsonPropertyName("callback_query")] ButtonPress? CallbackQuery);

public sealed record IncomingMessage(
    [property: JsonPropertyName("message_id")] long MessageId,
    [property: JsonPropertyName("chat")] TelegramChat Chat,
    [property: JsonPropertyName("text")] string? Text);

// A press on an inline button. Message is the message the button belongs to.
public sealed record ButtonPress(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("data")] string? Data,
    [property: JsonPropertyName("message")] IncomingMessage? Message);

public sealed record TelegramChat(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("title")] string? Title,
    [property: JsonPropertyName("first_name")] string? FirstName,
    [property: JsonPropertyName("last_name")] string? LastName,
    [property: JsonPropertyName("username")] string? Username);
