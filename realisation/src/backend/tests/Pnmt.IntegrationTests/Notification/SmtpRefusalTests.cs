using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MailKit.Security;
using Pnmt.Notification.Domain;
using Pnmt.Notification.Infrastructure;
using Pnmt.Notification.Templates;
using Shouldly;

namespace Pnmt.IntegrationTests.Notification;

/// <summary>Quels refus du destinataire abandonnent l'envoi (Guide A11), sans conteneur.</summary>
public sealed class SmtpRefusalTests
{
    private const string Address = "titulaire@seed.test.invalid";

    [Theory]
    [InlineData("550 5.1.1")]
    [InlineData("550 5.1.2")]
    [InlineData("501 5.1.3")]
    [InlineData("550 5.1.6")]
    [InlineData("550 5.1.10")]
    [InlineData("550 5.2.1")]
    public async Task A_refusal_of_the_mailbox_is_not_retried(string reply)
    {
        foreach (var announced in new[] { true, false })
        {
            await using var server = new FakeSmtpServer(reply, announced);

            (await SendAsync(server)).ShouldBe(NotificationStatus.Failed, $"ENHANCEDSTATUSCODES: {announced}");
        }
    }

    [Theory]
    [InlineData("550 5.7.1")]
    [InlineData("550")]
    [InlineData("550 5.1.8")]
    [InlineData("550 5.1.100")]
    [InlineData("550 relay denied, see 5.1.1")]
    [InlineData("553 5.7.1")]
    [InlineData("450 4.2.1")]
    public async Task Any_other_refusal_is_retried_without_the_server_reply(string reply)
    {
        foreach (var announced in new[] { true, false })
        {
            await using var server = new FakeSmtpServer(reply, announced);

            var failure = await Should.ThrowAsync<SmtpDeliveryException>(() => SendAsync(server));

            failure.ToString().ShouldNotContain(Address);
            failure.ToString().ShouldNotContain("refused");
        }
    }

    private static Task<NotificationStatus> SendAsync(FakeSmtpServer server)
    {
        var options = Options.Create(new SmtpOptions
        {
            Host = "127.0.0.1",
            Port = server.Port,
            Security = SecureSocketOptions.None,
            From = "plateforme@pnmt.test.invalid",
        });
        var sender = new SmtpEmailSender(options, NullLogger<SmtpEmailSender>.Instance);
        return sender.SendAsync(
            Address,
            new EmailContent("Objet", "Corps"),
            new NotificationKey(Guid.NewGuid(), TemplateCodes.RoleChanged, Guid.NewGuid()),
            TestContext.Current.CancellationToken);
    }
}
