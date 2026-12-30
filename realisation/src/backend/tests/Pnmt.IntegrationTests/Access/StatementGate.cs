using Npgsql;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

namespace Pnmt.IntegrationTests.Access;

/// <summary>
/// Retient la première instruction d'écriture sur une table, par un déclencheur qui attend un verrou tenu par le test :
/// deux requêtes sont ainsi réellement simultanées. Le déclencheur est retiré à la libération.
/// </summary>
public sealed class StatementGate : IAsyncDisposable
{
    private const string Waiting =
        "SELECT count(*) FROM pg_locks WHERE locktype = 'advisory' AND NOT granted " +
        "AND database = (SELECT oid FROM pg_database WHERE datname = current_database())";

    private readonly NpgsqlConnection _connection;
    private readonly string _table;

    private StatementGate(NpgsqlConnection connection, string table)
    {
        _connection = connection;
        _table = table;
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <param name="operation"><c>INSERT</c> ou <c>UPDATE</c>.</param>
    public static async Task<StatementGate> CloseAsync(string connectionString, string operation, string table)
    {
        var connection = new NpgsqlConnection(connectionString + ";Pooling=false");
        await connection.OpenAsync(Ct);
        var gate = new StatementGate(connection, table);
        await gate.ExecuteAsync(
            $"""
             CREATE SEQUENCE public.test_gate_seq;
             CREATE FUNCTION public.test_gate() RETURNS trigger LANGUAGE plpgsql AS $$
             BEGIN
                 IF nextval('public.test_gate_seq') = 1 THEN PERFORM pg_advisory_xact_lock(4242); END IF;
                 RETURN NULL;
             END $$;
             CREATE TRIGGER test_gate BEFORE {operation} ON {table} FOR EACH STATEMENT EXECUTE FUNCTION public.test_gate();
             SELECT pg_advisory_lock(4242);
             """);
        return gate;
    }

    /// <summary>
    /// Lance <paramref name="first"/>, retenue à son écriture, puis <paramref name="second"/> ; ouvre quand la seconde
    /// est terminée ou attend à son tour.
    /// </summary>
    public async Task<(HttpResponseMessage First, HttpResponseMessage Second)> RaceAsync(
        Func<Task<HttpResponseMessage>> first, Func<Task<HttpResponseMessage>> second)
    {
        var held = first();
        await Poll.UntilNotNullAsync(async () => await WaitingAsync() == 1 ? "held" : null);
        var other = second();
        await Poll.UntilNotNullAsync(async () => other.IsCompleted || await WaitingAsync() == 2 ? "arrived" : null);
        held.IsCompleted.ShouldBeFalse();
        await ExecuteAsync("SELECT pg_advisory_unlock(4242)");
        return (await held, await other);
    }

    public async ValueTask DisposeAsync()
    {
        await ExecuteAsync(
            $"""
             SELECT pg_advisory_unlock_all();
             DROP TRIGGER test_gate ON {_table};
             DROP FUNCTION public.test_gate();
             DROP SEQUENCE public.test_gate_seq;
             """);
        await _connection.DisposeAsync();
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var command = new NpgsqlCommand(sql, _connection);
        await command.ExecuteNonQueryAsync(Ct);
    }

    private async Task<long> WaitingAsync()
    {
        await using var command = new NpgsqlCommand(Waiting, _connection);
        return (long)(await command.ExecuteScalarAsync(Ct))!;
    }
}
