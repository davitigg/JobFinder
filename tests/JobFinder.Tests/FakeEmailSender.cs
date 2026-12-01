using JobFinder.Infrastructure.Email;

namespace JobFinder.Tests;

internal sealed class FakeEmailSender : IEmailSender
{
    public List<OutgoingEmail> Sent { get; } = [];

    public Exception? Throw { get; set; }

    public Task SendAsync(OutgoingEmail email, CancellationToken ct)
    {
        if (Throw is not null)
            throw Throw;
        Sent.Add(email);
        return Task.CompletedTask;
    }
}
