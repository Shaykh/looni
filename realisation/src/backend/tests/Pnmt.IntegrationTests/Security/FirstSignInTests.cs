using Npgsql;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

namespace Pnmt.IntegrationTests.Security;

/// <summary>Première connexion (RG-020) : profil, rôles, idempotence et refus.</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class FirstSignInTests(SecurityApiFixture api) : IClassFixture<SecurityApiFixture>
{
    private const string Allowed = SecurityResponses.Allowed;

    private static readonly string Reader = SecurityEndpoints.Policy(Policies.Pol034);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task US008_Ten_simultaneous_first_requests_create_one_profile_with_each_role_once()
    {
        await using var other = api.StartApi();
        var subject = Guid.NewGuid().ToString();
        var token = api.Tokens.Create(subject, email: $"{subject}@univ.test.invalid");
        var clients = Enumerable.Range(0, 10)
            .Select(index =>
            {
                var client = index % 2 == 0 ? api.CreateClient() : other.CreateClient();
                client.DefaultRequestHeaders.Authorization = new("Bearer", token);
                return client;
            })
            .ToArray();

        var outcomes = await Task.WhenAll(clients.Select(client => client.OutcomeAsync(Reader)));

        outcomes.ShouldAllBe(outcome => outcome == Allowed);
        (await CountAsync("SELECT count(*) FROM access.user_profile WHERE external_id = @subject", subject)).ShouldBe(1);
        (await RolesAsync(subject)).ShouldBe(["depositor", "reader"]);
        // Les rôles obtenus à la première connexion sont audités une seule fois, au nom du compte.
        await Poll.UntilNotNullAsync(async () => await FirstSignInEntriesAsync(subject) == 1 ? "audited" : null);
        await Task.Delay(TimeSpan.FromSeconds(1), Ct);
        (await FirstSignInEntriesAsync(subject)).ShouldBe(1);
        foreach (var client in clients)
        {
            client.Dispose();
        }
    }

    [Fact]
    public async Task First_sign_in_and_its_audit_entry_are_written_together()
    {
        var subject = Guid.NewGuid().ToString();
        var token = api.Tokens.Create(subject, email: $"{subject}@univ.test.invalid");
        using var client = api.CreateClient(token);
        // L'entrée d'audit est d'abord un message durable : son écriture est mise en échec.
        await ExecuteAsync(
            """
            CREATE FUNCTION public.test_refuse_envelope() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN RAISE EXCEPTION 'panne provoquee'; END $$;
            CREATE TRIGGER test_refuse_envelope BEFORE INSERT ON wolverine.wolverine_incoming_envelopes
            FOR EACH ROW WHEN (NEW.message_type LIKE '%RecordAuditEntry%')
            EXECUTE FUNCTION public.test_refuse_envelope();
            """);
        try
        {
            using var failed = await client.GetAsync(new Uri(Reader, UriKind.Relative), Ct);

            failed.IsSuccessStatusCode.ShouldBeFalse();
            (await CountAsync("SELECT count(*) FROM access.user_profile WHERE external_id = @subject", subject))
                .ShouldBe(0);
        }
        finally
        {
            await ExecuteAsync(
                """
                DROP TRIGGER test_refuse_envelope ON wolverine.wolverine_incoming_envelopes;
                DROP FUNCTION public.test_refuse_envelope();
                """);
        }

        (await client.OutcomeAsync(Reader)).ShouldBe(Allowed);
        await Poll.UntilNotNullAsync(async () => await FirstSignInEntriesAsync(subject) == 1 ? "audited" : null);
    }

    [Fact]
    public async Task Email_of_another_account_is_never_taken_over()
    {
        var email = $"{Guid.NewGuid():N}@univ.test.invalid";
        var owner = Guid.NewGuid().ToString();
        var intruder = Guid.NewGuid().ToString();
        using var first = api.CreateClient(api.Tokens.Create(owner, email: email));
        (await first.OutcomeAsync(Reader)).ShouldBe(Allowed);
        using var second = api.CreateClient(api.Tokens.Create(intruder, ["reader", "national-admin"], "mfa", email.ToUpperInvariant()));
        var console = Console.Out;
        using var captured = new StringWriter();
        using var synchronized = TextWriter.Synchronized(captured);

        Console.SetOut(synchronized);
        string outcome;
        try
        {
            outcome = await second.OutcomeAsync(Reader);
        }
        finally
        {
            Console.SetOut(console);
        }

        outcome.ShouldBe("access.denied");
        (await CountAsync("SELECT count(*) FROM access.user_profile WHERE external_id = @subject", intruder)).ShouldBe(0);
        (await CountAsync("SELECT count(*) FROM access.user_profile WHERE external_id = @subject", owner)).ShouldBe(1);
        (await first.OutcomeAsync(Reader)).ShouldBe(Allowed);
        var log = captured.ToString();
        log.ShouldContain("First sign-in refused");
        log.ShouldNotContain(email, Case.Insensitive);
    }

    [Fact]
    public async Task Service_account_without_email_gets_neither_profile_nor_role()
    {
        var subject = Guid.NewGuid().ToString();
        using var client = api.CreateClient(api.Tokens.Create(subject, ["reader"]));

        (await client.OutcomeAsync(Reader)).ShouldBe("access.denied");

        (await CountAsync("SELECT count(*) FROM access.user_profile WHERE external_id = @subject", subject)).ShouldBe(0);
    }

    [Fact]
    public async Task Unverified_email_gives_no_profile_and_does_not_reserve_the_address()
    {
        var email = $"{Guid.NewGuid():N}@univ.test.invalid";
        var unverified = Guid.NewGuid().ToString();
        var owner = Guid.NewGuid().ToString();
        using var first = api.CreateClient(api.Tokens.Create(unverified, email: email, emailVerified: false));
        using var second = api.CreateClient(api.Tokens.Create(owner, email: email));

        (await first.OutcomeAsync(Reader)).ShouldBe("access.denied");
        (await CountAsync("SELECT count(*) FROM access.user_profile WHERE external_id = @subject", unverified)).ShouldBe(0);
        (await second.OutcomeAsync(Reader)).ShouldBe(Allowed);
        (await RolesAsync(owner)).ShouldBe(["depositor", "reader"]);

        // Un profil existant n'est pas modifié par un jeton au courriel non vérifié.
        using var later = api.CreateClient(api.Tokens.Create(owner, email: email, emailVerified: false));
        (await later.OutcomeAsync(Reader)).ShouldBe(Allowed);
        (await RolesAsync(owner)).ShouldBe(["depositor", "reader"]);
    }

    private Task<long> FirstSignInEntriesAsync(string subject) => CountAsync(
        """
        SELECT count(*) FROM audit.audit_entry AS e
        JOIN access.user_profile AS u ON u.id = e.actor_user_id AND u.id = e.resource_id
        WHERE e.action = 'access.first-sign-in' AND u.external_id = @subject
        """,
        subject);

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Ct);
    }

    private async Task<long> CountAsync(string sql, string subject)
    {
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("subject", subject);
        return (long)(await command.ExecuteScalarAsync(Ct))!;
    }

    private async Task<string[]> RolesAsync(string subject)
    {
        await using var connection = await OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT a.role FROM access.role_assignment AS a
            JOIN access.user_profile AS u ON u.id = a.user_id WHERE u.external_id = @subject ORDER BY a.role
            """,
            connection);
        command.Parameters.AddWithValue("subject", subject);
        await using var reader = await command.ExecuteReaderAsync(Ct);
        var roles = new List<string>();
        while (await reader.ReadAsync(Ct))
        {
            roles.Add(reader.GetString(0));
        }

        return [.. roles];
    }

    private async Task<NpgsqlConnection> OpenAsync()
    {
        var connection = new NpgsqlConnection(api.Settings["ConnectionStrings:Pnmt"]);
        await connection.OpenAsync(Ct);
        return connection;
    }
}
