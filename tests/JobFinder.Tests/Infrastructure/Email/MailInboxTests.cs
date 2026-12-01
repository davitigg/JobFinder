using JobFinder.Infrastructure.Email;
using MimeKit;

namespace JobFinder.Tests.Infrastructure.Email;

public class MailInboxTests
{
    private const string GmailPass =
        "mx.google.com; dkim=pass header.i=@linkedin.com; spf=pass smtp.mailfrom=linkedin.com; dmarc=pass (p=REJECT sp=REJECT dis=NONE) header.from=linkedin.com";

    private static MimeMessage Email(params string[] authenticationResults)
    {
        var message = new MimeMessage();
        foreach (var value in authenticationResults)
            message.Headers.Add(HeaderId.AuthenticationResults, value);
        return message;
    }

    [Fact]
    public void IsAuthenticFrom_AcceptsGmailsDmarcPassForTheDomain() =>
        Assert.True(MailInbox.IsAuthenticFrom(Email(GmailPass), "linkedin.com", "mx.google.com"));

    [Fact]
    public void IsAuthenticFrom_RejectsAnotherDomain() =>
        Assert.False(MailInbox.IsAuthenticFrom(Email(GmailPass), "example.com", "mx.google.com"));

    [Fact]
    public void IsAuthenticFrom_RejectsADmarcFailure() =>
        Assert.False(MailInbox.IsAuthenticFrom(Email(GmailPass.Replace("dmarc=pass", "dmarc=fail")), "linkedin.com", "mx.google.com"));

    [Fact]
    public void IsAuthenticFrom_IgnoresAPassWrittenBelowGmailsOwnVerdict() =>
        Assert.False(MailInbox.IsAuthenticFrom(Email(GmailPass.Replace("dmarc=pass", "dmarc=fail"), GmailPass), "linkedin.com", "mx.google.com"));

    [Fact]
    public void IsAuthenticFrom_RejectsAVerdictFromAnotherServer() =>
        Assert.False(MailInbox.IsAuthenticFrom(Email(GmailPass.Replace("mx.google.com", "mx.example.com")), "linkedin.com", "mx.google.com"));

    [Theory]
    [InlineData("mx3.messagingengine.com", true)]
    [InlineData("messagingengine.com", true)]
    [InlineData("evilmessagingengine.com", false)]
    public void IsAuthenticFrom_AcceptsAHostOfTheAuthServerDomain(string server, bool accepted) =>
        Assert.Equal(accepted, MailInbox.IsAuthenticFrom(Email(GmailPass.Replace("mx.google.com", server)), "linkedin.com", "messagingengine.com"));

    [Theory]
    [InlineData("mx3.messagingengine.com", "set Email:AuthServer to messagingengine.com")]
    [InlineData("example.com", "set Email:AuthServer to example.com")]
    public void AuthServerAdvice_SuggestsADomainThatCoversEveryHost(string server, string advice) =>
        Assert.EndsWith(advice, MailInbox.AuthServerAdvice(Email(GmailPass.Replace("mx.google.com", server))));

    [Fact]
    public void IsAuthenticFrom_RejectsAnEmailWithoutAVerdict() =>
        Assert.False(MailInbox.IsAuthenticFrom(Email(), "linkedin.com", "mx.google.com"));
}
