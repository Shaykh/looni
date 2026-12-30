using System.Text.Json;
using Pnmt.IntegrationTests.Fixtures;
using Pnmt.Notification.Infrastructure;
using Shouldly;

namespace Pnmt.IntegrationTests.Notification;

/// <summary>Files quorum et leurs files de rejet : déclarées par tous, écoutées par <c>background</c> seul.</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class NotificationTopologyTests(NotificationApiFixture api) : IClassFixture<NotificationApiFixture>
{
    [Fact]
    public async Task Queues_are_quorum_with_a_dead_letter_queue_and_consumed_by_background_only()
    {
        var queues = await LinesAsync("list_queues", "name", "type");
        queues.Select(line => string.Join(' ', line))
            .Where(line => line.StartsWith("pnmt.notification.", StringComparison.Ordinal))
            .ShouldBe(
                NotificationApiFixture.Queues.SelectMany(queue => new[] { $"{queue} quorum", $"{queue}.dlq quorum" }),
                ignoreOrder: true);

        var bindings = (await LinesAsync("list_bindings", "source_name", "destination_name", "routing_key"))
            .Where(line => line.Length == 3 && line[0] is "pnmt.events" or "pnmt.commands")
            .Where(line => line[1].StartsWith("pnmt.notification.", StringComparison.Ordinal))
            .Select(line => string.Join(' ', line));
        bindings.ShouldBe(
            [
                "pnmt.events pnmt.notification.role-changed access.role-assigned.v1",
                "pnmt.events pnmt.notification.role-changed access.role-revoked.v1",
                "pnmt.events pnmt.notification.affiliation-requested access.affiliation-requested.v1",
                "pnmt.events pnmt.notification.affiliation-decided access.affiliation-request-decided.v1",
                "pnmt.events pnmt.notification.affiliation-expiring access.affiliation-expiring.v1",
                "pnmt.events pnmt.notification.provider-account-expiring access.provider-account-expiring.v1",
                "pnmt.commands pnmt.notification.send pnmt.notification.send",
            ],
            ignoreOrder: true);

        // Limite de relivraison explicite, et un chemin de rejet connu du courtier (catalogue §2) : sans lui, un
        // message qui atteint la limite serait détruit. L'exchange de rejet est fanout : la clé de routage, que le
        // message garde faute de x-dead-letter-routing-key, n'y compte pas.
        var arguments = await ArgumentsAsync();
        var exchanges = (await LinesAsync("list_exchanges", "name", "type"))
            .Where(line => line.Length == 2)
            .ToDictionary(line => line[0], line => line[1], StringComparer.Ordinal);
        exchanges["pnmt.events"].ShouldBe("topic");
        exchanges["pnmt.commands"].ShouldBe("direct");
        var routes = (await LinesAsync("list_bindings", "source_name", "destination_name"))
            .Where(line => line.Length == 2)
            .ToList();
        foreach (var queue in NotificationApiFixture.Queues)
        {
            var deadLetters = queue + NotificationTopology.DeadLetterSuffix;
            foreach (var (source, target) in new[] { (queue, deadLetters), (deadLetters, "wolverine-dead-letter-queue") })
            {
                arguments[source]["x-delivery-limit"].GetInt32().ShouldBe(20);
                var exchange = arguments[source]["x-dead-letter-exchange"].GetString()!;
                exchanges[exchange].ShouldBe("fanout");
                routes.Where(line => string.Equals(line[0], exchange, StringComparison.Ordinal))
                    .Select(line => line[1])
                    .ShouldBe([target]);
            }
        }

        api.StartWorker("ocr");
        (await ConsumedAsync()).ShouldBeEmpty();
        api.StartWorker("background");
        await Poll.UntilNotNullAsync(async () =>
            (await ConsumedAsync()).Count >= NotificationApiFixture.Queues.Length ? "consumed" : null);
        (await ConsumedAsync()).ShouldBe(NotificationApiFixture.Queues, ignoreOrder: true);
    }

    private async Task<Dictionary<string, Dictionary<string, JsonElement>>> ArgumentsAsync()
    {
        var output = await api.Containers.RabbitMqCtlAsync(
            "list_queues", "-p", api.VirtualHost, "--formatter", "json", "name", "arguments");
        using var queues = JsonDocument.Parse(output);
        return queues.RootElement.EnumerateArray().ToDictionary(
            queue => queue.GetProperty("name").GetString()!,
            // Chaque argument est un triplet [nom, type AMQP, valeur].
            queue => queue.GetProperty("arguments").EnumerateArray()
                .ToDictionary(
                    argument => argument[0].GetString()!, argument => argument[2].Clone(), StringComparer.Ordinal),
            StringComparer.Ordinal);
    }

    private async Task<IReadOnlyList<string>> ConsumedAsync() =>
        [.. (await LinesAsync("list_consumers"))
            .Select(line => line[0])
            .Where(queue => queue.StartsWith("pnmt.", StringComparison.Ordinal))];

    private async Task<IReadOnlyList<string[]>> LinesAsync(string command, params string[] columns)
    {
        var output = await api.Containers.RabbitMqCtlAsync(
            [command, "-p", api.VirtualHost, "--no-table-headers", .. columns]);
        return [.. output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.TrimEnd('\r').Split('\t'))];
    }
}
