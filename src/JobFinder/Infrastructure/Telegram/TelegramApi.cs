using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace JobFinder.Infrastructure.Telegram;

public sealed class TelegramApi(HttpClient http, IOptions<TelegramOptions> options)
{
    private const string NotConfigured = "Telegram is not configured. Set Telegram__BotToken and Telegram__ChatId in .env.";

    private readonly TelegramOptions _options = options.Value;

    public bool IsConfigured => _options.IsConfigured;

    public void EnsureConfigured() => RequireConfigured();

    // Only the configured chat may drive the bot; anyone can find and message a bot.
    public bool IsOwnChat(long chatId) =>
        _options.IsConfigured && _options.ChatId == chatId.ToString(CultureInfo.InvariantCulture);

    public async Task<long> SendAsync(TelegramMessage message, CancellationToken ct)
    {
        var token = RequireConfigured();
        var request = new SendMessageRequest(_options.ChatId!, message.Html, "HTML", NoPreview, message.Keyboard);

        var sent = await PostAsync<SentMessage>(token, "sendMessage", request, ct);
        return sent.MessageId;
    }

    public async Task EditAsync(long messageId, TelegramMessage message, CancellationToken ct)
    {
        var token = RequireConfigured();
        var request = new EditMessageRequest(_options.ChatId!, messageId, message.Html, "HTML", NoPreview, message.Keyboard ?? InlineKeyboard.None);
        try
        {
            await PostAsync<object>(token, "editMessageText", request, ct);
        }
        catch (TelegramException ex) when (ex.Message.Contains("message is not modified", StringComparison.Ordinal))
        {
            // Pressing a button twice can re-render identical content; Telegram rejects that as an error.
        }
    }

    // Stops the button's loading spinner. Text shows as a short toast, or as a dialog to dismiss when alert is set.
    public async Task AnswerButtonAsync(string buttonPressId, string? text, CancellationToken ct, bool alert = false)
    {
        var token = RequireConfigured();
        var shown = text is { Length: > MaxAnswerChars } ? text[..(MaxAnswerChars - 1)] + "…" : text;
        await PostAsync<bool>(token, "answerCallbackQuery", new AnswerCallbackRequest(buttonPressId, shown, alert), ct);
    }

    private const int MaxAnswerChars = 200;

    // Long polling: Telegram holds the request until an update arrives or PollTimeout passes.
    // Offset confirms every update before it, so Telegram stops resending them.
    public async Task<IReadOnlyList<TelegramUpdate>> GetUpdatesAsync(long? offset, CancellationToken ct)
    {
        var token = RequireConfigured();
        var request = new GetUpdatesRequest(offset, (int)_options.PollTimeout.TotalSeconds, ["message", "callback_query"]);
        return await PostAsync<List<TelegramUpdate>>(token, "getUpdates", request, ct);
    }

    public async Task<IReadOnlyList<(long ChatId, string Name)>> GetRecentChatsAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_options.BotToken))
            throw new TelegramException("Set Telegram__BotToken in .env first.");

        var updates = await PostAsync<List<TelegramUpdate>>(_options.BotToken, "getUpdates", new GetUpdatesRequest(null, 0, ["message"]), ct);
        return updates
            .Select(u => u.Message?.Chat)
            .OfType<TelegramChat>()
            .DistinctBy(c => c.Id)
            .Select(c => (c.Id, DisplayName(c)))
            .ToList();
    }

    public async Task<string> GetBotUsernameAsync(CancellationToken ct) =>
        (await PostAsync<BotUser>(RequireConfigured(), "getMe", new { }, ct)).Username;

    // Fails when the chat id is wrong or you never started a chat with the bot.
    public async Task<string> GetChatNameAsync(CancellationToken ct) =>
        DisplayName(await PostAsync<TelegramChat>(RequireConfigured(), "getChat", new ChatRequest(_options.ChatId!), ct));

    private static string DisplayName(TelegramChat chat) =>
        string.Join(" ", new[] { chat.Title, chat.FirstName, chat.LastName, chat.Username }.Where(s => !string.IsNullOrEmpty(s)));

    private static readonly LinkPreviewOptions NoPreview = new(IsDisabled: true);

    private string RequireConfigured() => _options.IsConfigured ? _options.BotToken : throw new TelegramException(NotConfigured);

    private async Task<T> PostAsync<T>(string token, string method, object request, CancellationToken ct)
    {
        using var response = await http.PostAsJsonAsync(MethodPath(token, method), request, ct);
        if (response.StatusCode == HttpStatusCode.Conflict)
            throw new TelegramException($"{method}: another JobFinder listener is already running with this bot.");
        if (!response.IsSuccessStatusCode)
            throw new TelegramException($"{method} returned {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync(ct)}");

        var body = await response.Content.ReadFromJsonAsync<TelegramResponse<T>>(ct);
        return body is { Ok: true, Result: { } result } ? result : throw new TelegramException($"{method} returned no result");
    }

    // Leading slash: the token contains a colon, so without it "bot123:abc/..." would parse as a URI scheme.
    // The URL holds the token, so errors name only the method, never the URL.
    private static string MethodPath(string botToken, string method) => $"/bot{botToken}/{method}";

    private sealed record TelegramResponse<T>([property: JsonPropertyName("ok")] bool Ok, [property: JsonPropertyName("result")] T? Result);

    private sealed record SentMessage([property: JsonPropertyName("message_id")] long MessageId);

    private sealed record SendMessageRequest(
        [property: JsonPropertyName("chat_id")] string ChatId,
        [property: JsonPropertyName("text")] string Text,
        [property: JsonPropertyName("parse_mode")] string ParseMode,
        [property: JsonPropertyName("link_preview_options")] LinkPreviewOptions LinkPreviewOptions,
        [property: JsonPropertyName("reply_markup"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] InlineKeyboard? ReplyMarkup);

    private sealed record EditMessageRequest(
        [property: JsonPropertyName("chat_id")] string ChatId,
        [property: JsonPropertyName("message_id")] long MessageId,
        [property: JsonPropertyName("text")] string Text,
        [property: JsonPropertyName("parse_mode")] string ParseMode,
        [property: JsonPropertyName("link_preview_options")] LinkPreviewOptions LinkPreviewOptions,
        [property: JsonPropertyName("reply_markup")] InlineKeyboard ReplyMarkup);

    private sealed record AnswerCallbackRequest(
        [property: JsonPropertyName("callback_query_id")] string CallbackQueryId,
        [property: JsonPropertyName("text"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Text,
        [property: JsonPropertyName("show_alert")] bool ShowAlert);

    private sealed record GetUpdatesRequest(
        [property: JsonPropertyName("offset"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? Offset,
        [property: JsonPropertyName("timeout")] int Timeout,
        [property: JsonPropertyName("allowed_updates")] string[] AllowedUpdates);

    private sealed record LinkPreviewOptions([property: JsonPropertyName("is_disabled")] bool IsDisabled);

    private sealed record BotUser([property: JsonPropertyName("username")] string Username);

    private sealed record ChatRequest([property: JsonPropertyName("chat_id")] string ChatId);
}

public sealed class TelegramException(string message) : Exception(message);
