using Npgsql;
using Pnmt.Api.Commands;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

namespace Pnmt.IntegrationTests.Identity;

/// <summary>
/// <c>Pnmt.Api --seed-demo</c> exécuté comme en exploitation, sur PostgreSQL et Keycloak réels. Un seul scénario :
/// les adresses du jeu sont fixes, et le Keycloak est partagé par la collection.
/// </summary>
[Trait("Category", "Integration")]
[Collection(KeycloakTestGroup.Name)]
public sealed class SeedDemoTests(KeycloakFixture keycloak, IdentityApiFixture fixture)
    : IClassFixture<IdentityApiFixture>
{
    // Douze signes, mais dans la liste des mots de passe refusés du realm.
    private const string RefusedPassword = "qwertyuiopas";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ApiFixture Api => fixture.Api;

    [Fact]
    public async Task Interrupted_seed_resumes_then_changes_nothing_and_accounts_can_sign_in()
    {
        var adminPassword = KeycloakFixture.NewPassword();
        var accountPassword = KeycloakFixture.NewPassword();

        // Interruption : Keycloak refuse le mot de passe du premier compte non national.
        var (stopped, stoppedOutput) = await RunAsync(adminPassword, RefusedPassword);

        stopped.ShouldBe(1, stoppedOutput);
        stoppedOutput.ShouldContain("institution-admin-a");
        stoppedOutput.ShouldNotContain(RefusedPassword);
        (await CountAsync("SELECT count(*) FROM access.user_profile")).ShouldBe(3);

        var (resumed, resumedOutput) = await RunAsync(adminPassword, accountPassword);

        resumed.ShouldBe(0, resumedOutput);
        resumedOutput.ShouldNotContain(adminPassword);
        resumedOutput.ShouldNotContain(accountPassword);
        foreach (var account in DemoDataset.Accounts)
        {
            resumedOutput.ShouldNotContain(account.Email, Case.Insensitive);
        }

        var seeded = await SnapshotAsync();
        seeded.ShouldBe(new Snapshot(
            Institutions: 2,
            Units: 5,
            Disciplines: 4,
            EmailDomains: 1,
            Users: DemoDataset.Accounts.Count,
            // Un rôle demandé par compte, et reader pour chacun.
            Assignments: DemoDataset.Accounts.Count * 2,
            PendingActivations: 0));

        // Modifications d'un recetteur.
        await ExecuteAsync("UPDATE organization.unit SET name = 'Renommé', acronym = 'RENOMME' WHERE acronym = 'UFL-DEMO'");
        await ExecuteAsync(
            "UPDATE access.user_profile SET status = 'suspended' WHERE email = 'deposant.b@pnmt.example'");

        var (again, againOutput) = await RunAsync(KeycloakFixture.NewPassword(), KeycloakFixture.NewPassword());

        again.ShouldBe(0, againOutput);
        againOutput.ShouldContain("nothing changed");
        (await SnapshotAsync()).ShouldBe(seeded);
        (await CountAsync("SELECT count(*) FROM organization.unit WHERE name = 'Renommé'")).ShouldBe(1);
        (await CountAsync("SELECT count(*) FROM access.user_profile WHERE status = 'suspended'")).ShouldBe(1);

        await SignInWithSeededPasswordsAsync(adminPassword, accountPassword);
    }

    // Le mot de passe semé ouvre une session ; le second facteur reste à enrôler.
    private async Task SignInWithSeededPasswordsAsync(string adminPassword, string accountPassword)
    {
        using var student = new KeycloakBrowser(keycloak);
        var signedIn = await student.SignInAsync(
            await student.AuthorizeAsync(), await AccountAsync("etudiant@etu.ufl.example", accountPassword));
        signedIn.Callback.ShouldNotBeNull(signedIn.Text);
        (await student.RedeemAsync(signedIn)).GetProperty("access_token").GetString().ShouldNotBeNullOrEmpty();

        using var admin = new KeycloakBrowser(keycloak);
        var enrolment = await admin.SignInAsync(
            await admin.AuthorizeAsync("mfa"), await AccountAsync("admin.national1@pnmt.example", adminPassword));
        enrolment.Callback.ShouldBeNull();
        var (_, done) = await admin.EnrolTotpAsync(enrolment);
        done.Callback.ShouldNotBeNull(done.Text);
        KeycloakBrowser.Claims(await admin.RedeemAsync(done))
            .GetProperty("resource_access").GetProperty("pnmt-api").GetProperty("roles").ToString()
            .ShouldContain("national-admin");
    }

    private async Task<TestAccount> AccountAsync(string email, string password)
    {
        var found = await keycloak.AdminGetAsync("/users?exact=true&email=" + Uri.EscapeDataString(email));
        return new TestAccount(found[0].GetProperty("id").GetString()!, email, password);
    }

    private Task<(int ExitCode, string Output)> RunAsync(string adminPassword, string accountPassword)
    {
        var settings = new Dictionary<string, string?>(Api.Settings, StringComparer.Ordinal)
        {
            [SeedSettings.EnabledKey] = "true",
            [SeedSettings.NationalAdminPasswordKey] = adminPassword,
            [SeedSettings.AccountPasswordKey] = accountPassword,
        };
        return ApiProcess.RunAsync("--seed-demo", settings, Ct);
    }

    private async Task<Snapshot> SnapshotAsync() => new(
        await CountAsync("SELECT count(*) FROM organization.unit WHERE parent_id IS NULL"),
        await CountAsync("SELECT count(*) FROM organization.unit WHERE parent_id IS NOT NULL"),
        await CountAsync("SELECT count(*) FROM organization.discipline"),
        await CountAsync("SELECT count(*) FROM organization.institution_email_domain"),
        await CountAsync("SELECT count(*) FROM access.user_profile"),
        await CountAsync("SELECT count(*) FROM access.role_assignment WHERE revoked_at IS NULL"),
        await CountAsync("SELECT count(*) FROM access.pending_activation"));

    private Task<long> CountAsync(string sql) => ScalarAsync<long>(sql);

    private async Task<T> ScalarAsync<T>(string sql)
    {
        await using var connection = new NpgsqlConnection(Api.Settings["ConnectionStrings:Pnmt"]);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync(Ct))!;
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(Api.Settings["ConnectionStrings:Pnmt"]);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        (await command.ExecuteNonQueryAsync(Ct)).ShouldBe(1);
    }

    private sealed record Snapshot(
        long Institutions,
        long Units,
        long Disciplines,
        long EmailDomains,
        long Users,
        long Assignments,
        long PendingActivations);
}
