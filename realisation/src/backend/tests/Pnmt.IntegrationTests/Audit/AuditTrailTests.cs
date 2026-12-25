using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using Pnmt.SharedKernel;
using Shouldly;
using Wolverine;
using Wolverine.Runtime;
using Wolverine.Runtime.Handlers;

namespace Pnmt.IntegrationTests.Audit;

[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class AuditTrailTests(AuditApiFixture api) : IClassFixture<AuditApiFixture>
{
    private const string UserAgent = "audit-tests/1.0";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Generated_chain_validates_then_audits_inside_the_transaction()
    {
        // Compile la chaîne. Wolverine ouvre la transaction avant la validation : une commande invalide l'annule.
        (await SendAsync(new AuditedRecord(Guid.CreateVersion7(), "order"))).ShouldBe(HttpStatusCode.OK);

        var runtime = (WolverineRuntime)api.Services.GetRequiredService<IWolverineRuntime>();
        var chain = runtime.Handlers.ChainFor<AuditedRecord>()!;
        var code = (string)typeof(HandlerChain)
            .GetProperty("SourceCode", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .GetValue(chain)!;

        int At(string fragment, int from = 0)
        {
            var index = code.IndexOf(fragment, from, StringComparison.Ordinal);
            index.ShouldBeGreaterThanOrEqualTo(0, fragment + " missing in:\n" + code);
            return index;
        }

        var validation = At("FluentValidationExecutor");
        var transaction = At("EnlistInOutbox");
        var begin = At("AuditMiddleware.Begin(");
        var handler = At("AuditedRecordHandler.Handle(");
        var complete = At("AuditMiddleware.CompleteWithResultAsync(");
        var discard = At("ResultRollback.DiscardAsync(");
        var save = At("SaveChangesAsync(");
        var commit = At("CommitAsync(");
        var rejected = At("AuditMiddleware.RejectedAsync(");
        new[] { transaction, validation, begin, handler, complete, discard, save, commit, rejected }.ShouldBeInOrder(customMessage: code);
    }

    [Fact]
    public async Task Successful_command_leaves_one_complete_entry()
    {
        var subject = Guid.NewGuid().ToString();
        var scope = Guid.CreateVersion7();
        var actor = await AccessSeed.AddUserAsync(
            api.Services,
            subject,
            new SubjectAssignment(Role.InstitutionAdmin, scope),
            new SubjectAssignment(Role.Reader, ScopeUnitId: null));
        var id = Guid.CreateVersion7();
        var startedAt = DateTime.UtcNow.AddSeconds(-1);
        // Le jeton annonce un rôle de plus que la base : il ne doit pas apparaître dans le journal.
        var token = api.Tokens.Create(subject, [Role.InstitutionAdmin, Role.Reader, Role.NationalAdmin], acr: "mfa");

        (await SendAsync(new AuditedRecord(id, "complete", ScopeUnitId: scope), token)).ShouldBe(HttpStatusCode.OK);

        var entry = (await EntriesAsync(id)).ShouldHaveSingleItem();
        entry.Outcome.ShouldBe("success");
        entry.Action.ShouldBe(AuditedRecord.Action);
        entry.ActorUserId.ShouldBe(actor);
        entry.ActorRoles.ShouldBe([Role.InstitutionAdmin, Role.Reader], ignoreOrder: true);
        entry.ResourceType.ShouldBe("ledger-entry");
        entry.ScopeUnitId.ShouldBe(scope);
        entry.UserAgent.ShouldBe(UserAgent);
        entry.Ip.ShouldBe(AuditEndpoints.ClientAddress);
        entry.CorrelationId.ShouldNotBeNullOrWhiteSpace();
        entry.OccurredAt.ShouldBeInRange(startedAt, DateTime.UtcNow.AddSeconds(1));
        entry.After.ShouldNotBeNull().ShouldContain("\"ownerLabel\": \"label\"");
        entry.Before.ShouldNotBeNull().ShouldContain("\"code\": \"complete\"");
        // Partition du mois, et non la partition par défaut.
        entry.Partition.ShouldBe($"audit.audit_entry_{entry.OccurredAt:yyyy_MM}");
    }

    [Fact]
    public async Task Secrets_and_student_numbers_never_reach_the_database()
    {
        var id = Guid.CreateVersion7();

        (await SendAsync(new AuditedRecord(id, "redaction"))).ShouldBe(HttpStatusCode.OK);

        var entry = (await EntriesAsync(id)).ShouldHaveSingleItem();
        entry.Before.ShouldNotBeNull().ShouldNotContain(AuditedRecordHandler.Secret);
        entry.Before.Split("[redacted]").Length.ShouldBe(8); // sept valeurs masquées
        // Ni dans le message durable.
        (await ScalarAsync(
            "SELECT count(*) FROM wolverine.wolverine_incoming_envelopes WHERE position(convert_to($1, 'UTF8') in body) > 0",
            AuditedRecordHandler.Secret)).ShouldBe(0L);
    }

    [Fact]
    public async Task State_that_is_not_an_object_is_refused()
    {
        var id = Guid.CreateVersion7();

        (await SendAsync(new AuditedRecord(id, "scalar", AuditedRecord.ScalarState))).ShouldBe(HttpStatusCode.InternalServerError);

        var entry = (await EntriesAsync(id)).ShouldHaveSingleItem();
        entry.Outcome.ShouldBe("failed");
        entry.After.ShouldBeNull();
    }

    [Theory]
    [InlineData(AuditedRecord.Deny, HttpStatusCode.Forbidden, "denied")]
    [InlineData(AuditedRecord.Fail, HttpStatusCode.Conflict, "failed")]
    [InlineData(AuditedRecord.Throw, HttpStatusCode.InternalServerError, "failed")]
    public async Task Refused_or_failed_command_leaves_one_entry_and_no_success(string mode, HttpStatusCode status, string outcome)
    {
        var id = Guid.CreateVersion7();
        var scope = Guid.CreateVersion7();

        var published = await api.QueueDepthAsync(AuditApiFixture.EventQueue);

        (await SendAsync(new AuditedRecord(id, "code-" + mode, mode, scope))).ShouldBe(status);

        // Rien d'écrit, et aucun EntryRecordedV1 émis : la transaction de la commande est annulée.
        (await ScalarAsync("SELECT count(*) FROM testledger.ledger_entry WHERE id = $1", id)).ShouldBe(0L);
        await Task.Delay(TimeSpan.FromSeconds(3), Ct);
        (await api.QueueDepthAsync(AuditApiFixture.EventQueue)).ShouldBe(published);
        var entry = (await EntriesAsync(id)).ShouldHaveSingleItem();
        entry.Outcome.ShouldBe(outcome);
        entry.ResourceType.ShouldBe("ledger-entry");
        entry.ScopeUnitId.ShouldBe(scope);
        entry.Before.ShouldBeNull();
        entry.After.ShouldBeNull();
    }

    [Fact]
    public async Task Successful_command_publishes_its_event()
    {
        // Témoin du test précédent : la file observée reçoit bien les événements validés.
        var published = await api.QueueDepthAsync(AuditApiFixture.EventQueue);

        (await SendAsync(new AuditedRecord(Guid.CreateVersion7(), "published"))).ShouldBe(HttpStatusCode.OK);

        await Poll.UntilNotNullAsync(async () =>
            await api.QueueDepthAsync(AuditApiFixture.EventQueue) == published + 1 ? "queued" : null);
    }

    [Fact]
    public async Task Command_cancelled_while_saving_leaves_no_success_entry()
    {
        var first = Guid.CreateVersion7();
        var second = Guid.CreateVersion7();
        (await SendAsync(new AuditedRecord(first, "duplicate"))).ShouldBe(HttpStatusCode.OK);

        (await SendAsync(new AuditedRecord(second, "duplicate"))).ShouldBe(HttpStatusCode.Conflict);

        (await EntriesAsync(second)).ShouldHaveSingleItem().Outcome.ShouldBe("failed");
    }

    [Fact]
    public async Task Command_cancelled_at_commit_leaves_no_success_entry()
    {
        var id = Guid.CreateVersion7();

        (await SendAsync(new AuditedRecord(id, AuditedRecord.RejectedAtCommit))).ShouldBe(HttpStatusCode.InternalServerError);

        (await ScalarAsync("SELECT count(*) FROM testledger.ledger_entry WHERE id = $1", id)).ShouldBe(0L);
        (await EntriesAsync(id)).ShouldHaveSingleItem().Outcome.ShouldBe("failed");
    }

    [Fact]
    public async Task Invalid_command_is_rejected_before_audit()
    {
        var id = Guid.CreateVersion7();

        (await SendAsync(new AuditedRecord(id, string.Empty))).ShouldBe(HttpStatusCode.UnprocessableEntity);

        (await EntriesAsync(id)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Command_without_database_is_audited_outside_http()
    {
        var succeeded = Guid.CreateVersion7();
        var failed = Guid.CreateVersion7();
        var notified = Guid.CreateVersion7();
        var thrown = Guid.CreateVersion7();
        await using var scope = api.Services.CreateAsyncScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();

        (await bus.InvokeAsync<Result<Guid>>(new AuditedPing(succeeded), Ct)).IsSuccess.ShouldBeTrue();
        (await bus.InvokeAsync<Result<Guid>>(new AuditedPing(failed, Fail: true), Ct)).IsFailure.ShouldBeTrue();
        await bus.InvokeAsync(new AuditedNotify(notified), Ct);
        await Should.ThrowAsync<InvalidOperationException>(() => bus.InvokeAsync(new AuditedNotify(thrown, Throw: true), Ct));

        var entry = (await EntriesAsync(succeeded)).ShouldHaveSingleItem();
        entry.Outcome.ShouldBe("success");
        entry.ActorUserId.ShouldBeNull();
        entry.ActorRoles.ShouldBeEmpty();
        entry.Ip.ShouldBeNull();
        entry.UserAgent.ShouldBeNull();
        (await EntriesAsync(failed)).ShouldHaveSingleItem().Outcome.ShouldBe("failed");
        (await EntriesAsync(notified)).ShouldHaveSingleItem().Outcome.ShouldBe("success");
        (await EntriesAsync(thrown)).ShouldHaveSingleItem().Outcome.ShouldBe("failed");
    }

    [Fact]
    public async Task Redelivered_message_is_recorded_once_and_stays_in_postgresql()
    {
        var resource = Guid.CreateVersion7();
        var message = new RecordAuditEntry
        {
            Id = Guid.CreateVersion7(),
            OccurredAt = DateTimeOffset.UtcNow,
            Action = "test.replay",
            ResourceId = resource,
            CorrelationId = "replay",
            Ip = "203.0.113.7",
        };
        await using var scope = api.Services.CreateAsyncScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();

        await bus.PublishAsync(message);
        await bus.PublishAsync(message);

        (await EntriesAsync(resource)).ShouldHaveSingleItem().Ip.ShouldBe("203.0.113.7");
        (await ScalarAsync("SELECT count(*) FROM wolverine.wolverine_dead_letters")).ShouldBe(0L);
        bus.PreviewSubscriptions(message).ShouldHaveSingleItem().Destination!.ToString().ShouldBe("local://" + AuditSetup.Queue + "/");
    }

    [Fact]
    public async Task Update_delete_and_truncate_are_refused_even_for_a_superuser_in_replica_mode()
    {
        var id = Guid.CreateVersion7();
        (await SendAsync(new AuditedRecord(id, "append-only"))).ShouldBe(HttpStatusCode.OK);
        var partition = (await EntriesAsync(id)).ShouldHaveSingleItem().Partition;
        (await ScalarAsync("SELECT rolsuper FROM pg_roles WHERE rolname = current_user")).ShouldBe(true);

        // Une ligne en partition par défaut, et une partition créée après la migration.
        await ExecuteAsync(InsertSql("2000-01-01"));
        await ExecuteAsync("SELECT audit.create_monthly_partition(DATE '2001-05-20')");
        await ExecuteAsync(InsertSql("2001-05-02"));

        foreach (var table in new[] { "audit.audit_entry", partition, "audit.audit_entry_default", "audit.audit_entry_2001_05" })
        {
            foreach (var statement in new[] { $"UPDATE {table} SET action = 'x'", $"DELETE FROM {table}", $"TRUNCATE {table}" })
            {
                foreach (var role in new[] { "origin", "replica" })
                {
                    var exception = await Should.ThrowAsync<PostgresException>(
                        () => ExecuteAsync($"SET session_replication_role = {role}; {statement}"));
                    exception.SqlState.ShouldBe(PostgresErrorCodes.InsufficientPrivilege, statement);
                }
            }
        }

        (await EntriesAsync(id)).ShouldHaveSingleItem().Action.ShouldBe(AuditedRecord.Action);
    }

    [Fact]
    public async Task Migration_creates_the_default_partition_and_thirteen_months_from_its_date()
    {
        var expected = Enumerable.Range(0, 13)
            .Select(offset => $"audit_entry_{DateTime.UtcNow.AddDays(1 - DateTime.UtcNow.Day).AddMonths(offset):yyyy_MM}")
            .Append("audit_entry_default");

        foreach (var name in expected)
        {
            (await ScalarAsync(
                "SELECT count(*) FROM pg_inherits WHERE inhparent = 'audit.audit_entry'::regclass AND inhrelid = to_regclass('audit.' || $1)",
                name)).ShouldBe(1L, name);
        }
    }

    private static string InsertSql(string day) =>
        $"""
        INSERT INTO audit.audit_entry (id, occurred_at, actor_roles, action, correlation_id, outcome)
        VALUES (gen_random_uuid(), '{day} 00:00:00+00', ARRAY[]::text[], 'test.manual', 'manual', 'success')
        """;

    private async Task<HttpStatusCode> SendAsync(AuditedRecord command, string? token = null)
    {
        using var client = api.CreateClient(token ?? api.Tokens.Create());
        client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        using var response = await client.PostAsJsonAsync(AuditEndpoints.Records, command, Ct);
        return response.StatusCode;
    }

    /// <summary>Entrées d'une ressource, une fois la file d'audit vidée.</summary>
    private async Task<IReadOnlyList<Entry>> EntriesAsync(Guid resourceId)
    {
        await Poll.UntilNotNullAsync(async () => (long)(await ScalarAsync(
            "SELECT count(*) FROM wolverine.wolverine_incoming_envelopes WHERE received_at LIKE 'local://audit%' AND status <> 'Handled'"))! == 0
            ? "drained"
            : null);

        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT action, outcome, actor_user_id, actor_roles, resource_type, scope_unit_id, host(ip), user_agent,
                   correlation_id, occurred_at, before::text, after::text, tableoid::regclass::text
            FROM audit.audit_entry WHERE resource_id = $1
            """,
            connection);
        command.Parameters.Add(new NpgsqlParameter { Value = resourceId });
        await using var reader = await command.ExecuteReaderAsync(Ct);

        string? Text(int ordinal) => reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
        Guid? Identifier(int ordinal) => reader.IsDBNull(ordinal) ? null : reader.GetGuid(ordinal);

        var entries = new List<Entry>();
        while (await reader.ReadAsync(Ct))
        {
            entries.Add(new Entry(
                reader.GetString(0), reader.GetString(1), Identifier(2), reader.GetFieldValue<string[]>(3), Text(4),
                Identifier(5), Text(6), Text(7), reader.GetString(8), reader.GetDateTime(9), Text(10), Text(11),
                reader.GetString(12)));
        }

        return entries;
    }

    private async Task<NpgsqlConnection> OpenAsync()
    {
        // Sans pool : certains essais changent un paramètre de session.
        var connection = new NpgsqlConnection(api.Settings["ConnectionStrings:Pnmt"] + ";Pooling=false");
        await connection.OpenAsync(Ct);
        return connection;
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Ct);
    }

    private async Task<object?> ScalarAsync(string sql, object? parameter = null)
    {
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        if (parameter is not null)
        {
            command.Parameters.Add(new NpgsqlParameter { Value = parameter });
        }

        return await command.ExecuteScalarAsync(Ct);
    }

    private sealed record Entry(
        string Action,
        string Outcome,
        Guid? ActorUserId,
        string[] ActorRoles,
        string? ResourceType,
        Guid? ScopeUnitId,
        string? Ip,
        string? UserAgent,
        string CorrelationId,
        DateTime OccurredAt,
        string? Before,
        string? After,
        string Partition);
}
