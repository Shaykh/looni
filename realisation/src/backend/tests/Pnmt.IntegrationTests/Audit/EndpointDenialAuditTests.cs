using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

namespace Pnmt.IntegrationTests.Audit;

/// <summary>403 prononcés par la politique d'un endpoint d'écriture, avant le bus (Sécurité §10).</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class EndpointDenialAuditTests(EndpointDenialFixture api) : IClassFixture<EndpointDenialFixture>
{
    private const string UserAgent = "denial-tests/1.0";
    private const string Institutions = "/api/backoffice/v1/organizations";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Insufficient_role_on_a_write_leaves_one_denied_entry()
    {
        var (actor, client) = await ActorAsync("mfa", new SubjectAssignment(Role.InstitutionAdmin, Guid.CreateVersion7()));

        using var response = await client.PostAsJsonAsync(Institutions, new { name = "x" }, Ct);

        (await CodeAsync(response, HttpStatusCode.Forbidden)).ShouldBe("access.denied");
        var entry = (await EntriesAsync(actor)).ShouldHaveSingleItem();
        entry.Action.ShouldBe("organization.create-institution");
        entry.Outcome.ShouldBe("denied");
        entry.ActorRoles.ShouldBe([Role.InstitutionAdmin]);
        entry.ResourceType.ShouldBeNull();
        entry.ResourceId.ShouldBeNull();
        entry.Ip.ShouldBe(AuditEndpoints.ClientAddress);
        entry.UserAgent.ShouldBe(UserAgent);
        entry.CorrelationId.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Missing_second_factor_on_a_write_is_traced_with_the_resource_of_the_route()
    {
        var unit = Guid.CreateVersion7();
        var (actor, client) = await ActorAsync("pwd", new SubjectAssignment(Role.InstitutionAdmin, unit));

        using var response = await client.PatchAsJsonAsync($"{Institutions}/{unit}", new { name = "x" }, Ct);

        (await CodeAsync(response, HttpStatusCode.Forbidden)).ShouldBe("auth.mfa-required");
        var entry = (await EntriesAsync(actor)).ShouldHaveSingleItem();
        entry.Action.ShouldBe("organization.update-unit");
        entry.Outcome.ShouldBe("denied");
        entry.ActorRoles.ShouldBeEmpty();
        entry.ResourceType.ShouldBe("organization-unit");
        entry.ResourceId.ShouldBe(unit);
    }

    [Fact]
    public async Task Neither_an_anonymous_call_nor_a_refused_read_is_traced()
    {
        var (actor, client) = await ActorAsync("mfa", new SubjectAssignment(Role.Reader, ScopeUnitId: null));
        var before = await CountAsync();

        using var anonymous = api.CreateClient();
        using var unauthenticated = await anonymous.PostAsJsonAsync(Institutions, new { name = "x" }, Ct);
        unauthenticated.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        using var read = await client.GetAsync(
            new Uri($"{Institutions}/{Guid.CreateVersion7()}/history", UriKind.Relative), Ct);
        (await CodeAsync(read, HttpStatusCode.Forbidden)).ShouldBe("access.denied");

        (await EntriesAsync(actor)).ShouldBeEmpty();
        (await CountAsync()).ShouldBe(before);
    }

    [Fact]
    public async Task A_lost_trace_does_not_change_the_403()
    {
        var (actor, client) = await ActorAsync("mfa", new SubjectAssignment(Role.Reader, ScopeUnitId: null));
        await ExecuteAsync("ALTER TABLE wolverine.wolverine_incoming_envelopes RENAME TO incoming_unavailable");
        try
        {
            using var response = await client.PostAsJsonAsync(Institutions, new { name = "x" }, Ct);

            (await CodeAsync(response, HttpStatusCode.Forbidden)).ShouldBe("access.denied");
        }
        finally
        {
            await ExecuteAsync("ALTER TABLE wolverine.incoming_unavailable RENAME TO wolverine_incoming_envelopes");
        }

        // L'enregistrement a bien échoué : rien n'arrive au journal.
        (await EntriesAsync(actor)).ShouldBeEmpty();
    }

    private static async Task<string?> CodeAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        response.StatusCode.ShouldBe(status);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return problem.RootElement.GetProperty("code").GetString();
    }

    private async Task<(Guid Actor, HttpClient Client)> ActorAsync(string acr, params SubjectAssignment[] assignments)
    {
        var subject = Guid.NewGuid().ToString();
        var actor = await AccessSeed.AddUserAsync(api.Services, subject, assignments);
        var client = api.CreateClient(api.Tokens.Create(subject, acr: acr));
        client.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        return (actor, client);
    }

    private async Task<long> CountAsync()
    {
        await DrainAsync();
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand("SELECT count(*) FROM audit.audit_entry", connection);
        return (long)(await command.ExecuteScalarAsync(Ct))!;
    }

    private Task<string> DrainAsync() => Poll.UntilNotNullAsync(async () =>
    {
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM wolverine.wolverine_incoming_envelopes WHERE received_at LIKE 'local://audit%' AND status <> 'Handled'",
            connection);
        return (long)(await command.ExecuteScalarAsync(Ct))! == 0 ? "drained" : null;
    });

    private async Task<IReadOnlyList<Entry>> EntriesAsync(Guid actor)
    {
        await DrainAsync();
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT action, outcome, actor_roles, resource_type, resource_id, host(ip), user_agent, correlation_id
            FROM audit.audit_entry WHERE actor_user_id = $1
            """,
            connection);
        command.Parameters.Add(new NpgsqlParameter { Value = actor });
        await using var reader = await command.ExecuteReaderAsync(Ct);

        string? Text(int ordinal) => reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

        var entries = new List<Entry>();
        while (await reader.ReadAsync(Ct))
        {
            entries.Add(new Entry(
                reader.GetString(0), reader.GetString(1), reader.GetFieldValue<string[]>(2), Text(3),
                reader.IsDBNull(4) ? null : reader.GetGuid(4), Text(5), Text(6), reader.GetString(7)));
        }

        return entries;
    }

    private async Task<NpgsqlConnection> OpenAsync()
    {
        var connection = new NpgsqlConnection(api.Settings["ConnectionStrings:Pnmt"]);
        await connection.OpenAsync(Ct);
        return connection;
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Ct);
    }

    private sealed record Entry(
        string Action,
        string Outcome,
        string[] ActorRoles,
        string? ResourceType,
        Guid? ResourceId,
        string? Ip,
        string? UserAgent,
        string CorrelationId);
}
