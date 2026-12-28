using Pnmt.IntegrationTests.Fixtures;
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

        api.StartWorker("ocr");
        (await ConsumedAsync()).ShouldBeEmpty();
        api.StartWorker("background");
        await Poll.UntilNotNullAsync(async () =>
            (await ConsumedAsync()).Count >= NotificationApiFixture.Queues.Length ? "consumed" : null);
        (await ConsumedAsync()).ShouldBe(NotificationApiFixture.Queues, ignoreOrder: true);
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
