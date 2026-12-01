using System.Net;
using System.Text;
using JobFinder.Domain;
using JobFinder.Features.Applying;
using JobFinder.Features.Bot;
using JobFinder.Infrastructure.Persistence;
using JobFinder.Infrastructure.Telegram;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace JobFinder.Tests.Features.Bot;

public sealed class BotUpdateHandlerTests : DatabaseTest, IDisposable
{
    private const long ChatId = 42;
    private const long CardMessageId = 10;

    private readonly string _profilePath = Path.GetTempFileName();
    private readonly string _cvPath = Path.GetTempFileName();
    private readonly FakeEmailSender _sender = new();
    private readonly FakeTelegram _telegram = new();

    public BotUpdateHandlerTests() => File.WriteAllText(_profilePath, "person:\n  name: Nino Beridze\n");

    public void Dispose()
    {
        File.Delete(_profilePath);
        File.Delete(_cvPath);
    }

    [Fact]
    public async Task Send_OnTheJobsCardSendsTheDraftAndShowsTheCardAgain()
    {
        var draft = await DraftAsync();

        await PressAsync($"send:{draft.Id}", CardMessageId);

        Assert.Single(_sender.Sent);
        Assert.Equal(["editMessageText", "answerCallbackQuery"], _telegram.Calls.Select(call => call.Method));
    }

    // Old cards stay in the chat; after a relisting or a fresh database their ids can mean another draft.
    [Fact]
    public async Task Send_OnAnOlderCardSendsNothing()
    {
        var draft = await DraftAsync();

        await PressAsync($"send:{draft.Id}", messageId: 9);

        Assert.Empty(_sender.Sent);
        Assert.Equal(ApplicationStatus.Draft, (await Fresh().Applications.SingleAsync()).Status);
        var answer = Assert.Single(_telegram.Calls);
        Assert.Contains("This card is out of date.", answer.Body);
    }

    private async Task<JobApplication> DraftAsync()
    {
        var job = TestJobs.Create();
        job.Assess(TestJobs.Assessment(applyEmail: "hr@bank.ge"));
        job.MarkNotified(TestJobs.Now, CardMessageId);
        await SaveAsync(job);
        return await Applications().DraftAsync(job, CancellationToken.None);
    }

    private Task PressAsync(string data, long messageId)
    {
        var chat = new TelegramChat(ChatId, null, null, null, null);
        var update = new TelegramUpdate(1, null, new ButtonPress("press", data, new IncomingMessage(messageId, chat, null)));
        return Handler().HandleAsync(update, CancellationToken.None);
    }

    private BotUpdateHandler Handler()
    {
        var db = Fresh();
        var telegram = new TelegramApi(
            new HttpClient(_telegram) { BaseAddress = new Uri("https://telegram.test/") },
            Options.Create(new TelegramOptions { BotToken = "token", ChatId = ChatId.ToString(), ApiBaseUrl = new Uri("https://telegram.test/") }));
        return new BotUpdateHandler(telegram, Applications(db), db, TimeProvider.System, NullLogger<BotUpdateHandler>.Instance);
    }

    private ApplicationService Applications(JobFinderDbContext? db = null) => new(
        db ?? Fresh(),
        _sender,
        Options.Create(new ApplyingOptions
        {
            CvPath = _cvPath,
            ProfilePath = _profilePath,
            DefaultLanguage = "en",
            Templates = new() { ["en"] = "CV for the {position} position." },
        }),
        TimeProvider.System,
        NullLogger<ApplicationService>.Instance);

    private sealed class FakeTelegram : HttpMessageHandler
    {
        public List<(string Method, string Body)> Calls { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls.Add((request.RequestUri!.Segments[^1], await request.Content!.ReadAsStringAsync(ct)));
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"ok":true,"result":true}""", Encoding.UTF8, "application/json"),
            };
        }
    }
}
