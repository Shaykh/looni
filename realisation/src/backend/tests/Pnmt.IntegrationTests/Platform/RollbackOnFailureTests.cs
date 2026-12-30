using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pnmt.IntegrationTests.Fixtures;
using Pnmt.SharedKernel;
using Shouldly;
using Wolverine;

namespace Pnmt.IntegrationTests.Platform;

/// <summary>Un <see cref="Result"/> en échec n'écrit rien et ne publie rien, sur une commande non auditée.</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class RollbackOnFailureTests(RefusalApiFixture api) : IClassFixture<RefusalApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Failed_result_rolls_back_every_write_and_drops_every_message()
    {
        api.StartWorker("background");
        var refused = Guid.CreateVersion7();
        var accepted = Guid.CreateVersion7();

        var failure = await InvokeAsync<Result>(new RecordThenRefuse(refused, Refuse: true));
        // Témoin : la même commande acceptée écrit ses trois lignes et ses deux messages partent.
        var success = await InvokeAsync<Result>(new RecordThenRefuse(accepted, Refuse: false));

        failure.Error.ShouldBe(RefusedCommands.Error);
        success.IsSuccess.ShouldBeTrue();
        await DeliveredAsync(accepted, 2);
        await Task.Delay(TimeSpan.FromSeconds(3), Ct);
        (await RowsAsync(accepted)).ShouldBe(3);
        (await RowsAsync(refused)).ShouldBe(0);
        api.Deliveries.Of(refused).ShouldBeEmpty();
        (await ScalarAsync("SELECT count(*) FROM wolverine.wolverine_outgoing_envelopes")).ShouldBe(0);
    }

    [Fact]
    public async Task Failed_result_of_a_command_without_transaction_drops_every_message()
    {
        api.StartWorker("background");
        var refused = Guid.CreateVersion7();
        var accepted = Guid.CreateVersion7();

        var failure = await InvokeAsync<Result<Guid>>(new PublishThenRefuse(refused, Refuse: true));
        var success = await InvokeAsync<Result<Guid>>(new PublishThenRefuse(accepted, Refuse: false));

        failure.Error.ShouldBe(RefusedCommands.Error);
        success.Value.ShouldBe(accepted);
        await DeliveredAsync(accepted, 2);
        await Task.Delay(TimeSpan.FromSeconds(3), Ct);
        api.Deliveries.Of(refused).ShouldBeEmpty();
    }

    [Fact]
    public async Task Failed_result_from_a_queue_is_acknowledged_once_without_write_or_message()
    {
        api.StartWorker("background");
        var id = Guid.CreateVersion7();
        await using var scope = api.Services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<IMessageBus>().PublishAsync(new RefuseFromBroker(id));

        await DeliveredAsync(id, 1);
        await Task.Delay(TimeSpan.FromSeconds(3), Ct);
        // Ni rejeu ni file de rejet ; la réception durable a marqué le message traité.
        api.Deliveries.Of(id).ShouldHaveSingleItem().Transport.ShouldBe("attempt");
        (await RowsAsync(id)).ShouldBe(0);
        (await api.QueueDepthAsync(RefusalApiFixture.RefusalQueue)).ShouldBe(0);
        const string Inbox = "SELECT count(*) FROM wolverine.wolverine_incoming_envelopes WHERE message_type LIKE '%RefuseFromBroker'";
        (await ScalarAsync(Inbox + " AND status = 'Handled'")).ShouldBe(1);
        (await ScalarAsync(Inbox + " AND status <> 'Handled'")).ShouldBe(0);
        (await ScalarAsync("SELECT count(*) FROM wolverine.wolverine_dead_letters")).ShouldBe(0);
    }

    private async Task<T> InvokeAsync<T>(object command)
    {
        await using var scope = api.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync<T>(command, Ct);
    }

    private Task<string> DeliveredAsync(Guid id, int count) => Poll.UntilNotNullAsync(
        () => Task.FromResult(api.Deliveries.Of(id).Count >= count ? "delivered" : null));

    private Task<long> RowsAsync(Guid id) => ScalarAsync(
        $"SELECT count(*) FROM {LedgerDbContext.Schema}.ledger_entry WHERE owner_label = '{id:N}'");

    private async Task<long> ScalarAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(api.Settings["ConnectionStrings:Pnmt"]);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        return (long)(await command.ExecuteScalarAsync(Ct))!;
    }
}
