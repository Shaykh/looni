using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pnmt.IntegrationTests.Fixtures;
using Pnmt.Notification.Contracts.Commands;
using Pnmt.Notification.Infrastructure;
using Shouldly;

namespace Pnmt.IntegrationTests.Platform;

/// <summary>Qui publie, qui écoute, qui traite : API et workers réels sur le même broker.</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class HostTopologyTests(LedgerApiFixture api) : IClassFixture<LedgerApiFixture>
{
    [Fact]
    public async Task Event_published_by_the_api_is_handled_once_by_the_background_worker_only()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = api.CreateClient(api.Tokens.Create());

        // API seule, puis avec un worker d'un autre profil : aucune file RabbitMQ n'a de consommateur.
        (await ConsumersAsync()).ShouldBeEmpty();
        api.StartWorker("ocr");
        (await ConsumersAsync()).ShouldBeEmpty();

        var id = Guid.CreateVersion7();
        using var response = await client.PostAsJsonAsync(LedgerEndpoints.Entries, new RecordEntry(id, "topology", "label"), ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        // Le message attend dans la file, bien que l'API connaisse son handler.
        await Poll.UntilNotNullAsync(async () => await api.QueueDepthAsync(LedgerApiFixture.Queue) == 1 ? "queued" : null);
        await Task.Delay(TimeSpan.FromSeconds(3), ct);
        api.Deliveries.Of(id).ShouldBeEmpty();

        api.StartWorker("background");

        var delivery = await Poll.UntilNotNullAsync(() => Task.FromResult(api.Deliveries.Of(id) is [var first, ..] ? first : null));
        await Task.Delay(TimeSpan.FromSeconds(3), ct);
        api.Deliveries.Of(id).ShouldHaveSingleItem();
        delivery.Host.ShouldBe("background");
        delivery.Transport.ShouldBe("rabbitmq");
        (await api.QueueDepthAsync(LedgerApiFixture.Queue)).ShouldBe(0);
        // Le consommateur écoute aussi sa file de réponse Wolverine, absente des hôtes qui ne consomment pas.
        (await ConsumersAsync())
            .Where(queue => !queue.StartsWith("wolverine.response.", StringComparison.Ordinal))
            .ShouldBe(
                [
                    LedgerApiFixture.Queue,
                    NotificationTopology.RoleQueue,
                    NotificationTopology.AffiliationRequestedQueue,
                    NotificationTopology.AffiliationDecidedQueue,
                    NotificationTopology.AffiliationExpiringQueue,
                    NotificationTopology.ProviderExpiringQueue,
                    SendNotificationV1.QueueName,
                ],
                ignoreOrder: true);
    }

    [Fact]
    public async Task Local_message_stays_in_the_process_and_is_stored_before_handling()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = api.CreateClient(api.Tokens.Create());
        var id = Guid.CreateVersion7();

        using var response = await client.PostAsync(new Uri($"{LedgerEndpoints.LocalMessages}/{id}", UriKind.Relative), content: null, ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var delivery = await Poll.UntilNotNullAsync(() => Task.FromResult(api.Deliveries.Of(id) is [var first, ..] ? first : null));
        delivery.ShouldBe(new Delivery("api", id, "local"));
        // File locale durable : le message est passé par la boîte de réception PostgreSQL.
        (await ScalarAsync("SELECT count(*) FROM wolverine.wolverine_incoming_envelopes WHERE received_at LIKE 'local://%keeplocal%'"))
            .ShouldBeGreaterThanOrEqualTo(1);
    }

    /// <summary>Noms des files consommées sur le virtual host de la classe.</summary>
    private async Task<IReadOnlyList<string>> ConsumersAsync()
    {
        var output = await api.Containers.RabbitMqCtlAsync("list_consumers", "-p", api.VirtualHost, "--no-table-headers");
        return [.. output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split('\t')[0])];
    }

    private async Task<long> ScalarAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(api.Settings["ConnectionStrings:Pnmt"]);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        return (long)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }
}
