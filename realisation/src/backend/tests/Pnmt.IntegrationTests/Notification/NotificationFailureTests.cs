using System.Globalization;
using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.IntegrationTests.Access;
using Pnmt.IntegrationTests.Fixtures;
using Pnmt.Notification.Contracts.Commands;
using Pnmt.Notification.Infrastructure;
using Shouldly;

using static Pnmt.IntegrationTests.Access.AccessApiFixture;
using static Pnmt.IntegrationTests.Notification.NotificationApiFixture;

namespace Pnmt.IntegrationTests.Notification;

/// <summary>Serveur de messagerie en panne ou qui refuse. Chaque test arrête son worker.</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class NotificationFailureTests(NotificationApiFixture api) : IClassFixture<NotificationApiFixture>
{
    private const string DeadLetters = SendNotificationV1.QueueName + NotificationTopology.DeadLetterSuffix;

    [Theory]
    [InlineData("451 4.3.0", 451)]
    [InlineData("550 5.7.1", 550)]
    [InlineData("550", 550)]
    public async Task Unavailable_smtp_is_retried_then_dead_lettered(string reply, int status)
    {
        await using var server = new FakeSmtpServer(reply);
        using var holder = await api.ReaderAsync();
        using var worker = StartWorker(server.Port);

        await PublishExpiryAsync(holder);

        // Les délais réels (jusqu'à 5 min) sont sautés en avançant la date de reprise enregistrée par le bus.
        var deadline = DateTime.UtcNow.AddMinutes(2);
        // La file est lue, et non comptée : le compte du courtier retarde sur elle, et les cas la partagent.
        var headers = new List<string>();
        await using var deadLetters = await BrokerTap.ReadAsync(api, DeadLetters);
        var bodies = new List<string>();
        while (bodies.Count == 0)
        {
            DateTime.UtcNow.ShouldBeLessThan(deadline, $"{server.Refusals} attempts");
            await api.SqlAsync(
                "UPDATE wolverine.wolverine_incoming_envelopes SET execution_time = now() WHERE status = 'Scheduled'");
            await Task.Delay(TimeSpan.FromMilliseconds(500), Ct);
            bodies.AddRange(await deadLetters.DrainAsync(headers));
        }

        // Un essai et cinq reprises (DAT §6).
        server.Refusals.ShouldBe(6);
        (await api.CountAsync(holder.UserId, "failed")).ShouldBe(1);

        bodies.ShouldHaveSingleItem();
        ShouldNotCarry(holder, bodies.Concat(headers).Concat(api.Logs.Entries));
        api.Logs.Entries.ShouldContain(entry =>
            entry.Contains(
                $"SMTP delivery failed (SmtpCommandException, status {status})", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Permanently_refused_address_is_not_retried()
    {
        await using var server = new FakeSmtpServer("550 5.1.1");
        using var holder = await api.ReaderAsync();
        using var worker = StartWorker(server.Port);

        await PublishExpiryAsync(holder);

        await Poll.UntilNotNullAsync(async () => await api.CountAsync(holder.UserId, "failed") == 1 ? "failed" : null);
        await Task.Delay(TimeSpan.FromSeconds(8), Ct);
        server.Refusals.ShouldBe(1);
        (await api.QueueDepthAsync(SendNotificationV1.QueueName)).ShouldBe(0);
        (await api.ScalarAsync(
            "SELECT count(*) FROM wolverine.wolverine_incoming_envelopes WHERE status = 'Scheduled'")).ShouldBe(0);
        ShouldNotCarry(holder, api.Logs.Entries);
    }

    [Fact]
    public async Task Scheduled_retry_waits_for_a_background_worker()
    {
        await using var server = new FakeSmtpServer("451 4.3.0");
        using var holder = await api.ReaderAsync();
        api.StartWorker("ocr");

        using (StartWorker(server.Port))
        {
            await PublishExpiryAsync(holder);
            await Poll.UntilNotNullAsync(async () => await api.ScalarAsync(
                "SELECT count(*) FROM wolverine.wolverine_incoming_envelopes WHERE status = 'Scheduled'") > 0
                    ? "scheduled" : null);
        }

        var attempts = server.Refusals;

        // Plus de worker background : l'API et l'autre profil ne doivent pas exécuter la reprise échue.
        await api.SqlAsync(
            "UPDATE wolverine.wolverine_incoming_envelopes SET execution_time = now() WHERE status = 'Scheduled'");
        await Task.Delay(TimeSpan.FromSeconds(20), Ct);

        server.Refusals.ShouldBe(attempts);
        // L'API et l'autre profil visent la messagerie de test : s'ils consommaient, l'envoi aboutirait.
        (await api.CountAsync(holder.UserId, "sent")).ShouldBe(0);
        (await api.MailsToAsync(AddressOf(holder))).ShouldBeEmpty();

        // Avec un serveur disponible, la reprise aboutit : le test ne laisse rien de planifié aux suivants.
        using var worker = api.StartDisposableWorker(new Dictionary<string, string?>(StringComparer.Ordinal));
        await Poll.UntilNotNullAsync(async () =>
        {
            await api.SqlAsync(
                "UPDATE wolverine.wolverine_incoming_envelopes SET execution_time = now() WHERE status = 'Scheduled'");
            return await api.CountAsync(holder.UserId, "sent") == 1 ? "sent" : null;
        });
    }

    private static void ShouldNotCarry(Actor holder, IEnumerable<string> texts) =>
        texts.Where(text => text.Contains(AddressOf(holder), StringComparison.OrdinalIgnoreCase)).ShouldBeEmpty();

    private IDisposable StartWorker(int smtpPort) => api.StartDisposableWorker(new Dictionary<string, string?>(StringComparer.Ordinal)
    {
        ["Pnmt:Smtp:Host"] = "127.0.0.1",
        ["Pnmt:Smtp:Port"] = smtpPort.ToString(CultureInfo.InvariantCulture),
    });

    private Task PublishExpiryAsync(Actor holder) => api.PublishRawAsync(EventEnvelope(
        "access.affiliation-expiring.v1",
        new AffiliationExpiringV1(
            Guid.NewGuid(), holder.UserId, Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30))));
}
