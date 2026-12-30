using Npgsql;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

namespace Pnmt.IntegrationTests.Identity;

/// <summary><c>Pnmt.Api --bootstrap-admin</c> exécuté comme en exploitation (RG-027).</summary>
[Trait("Category", "Integration")]
[Collection(KeycloakTestGroup.Name)]
public sealed class BootstrapAdminTests(KeycloakFixture keycloak, IdentityApiFixture fixture)
    : IClassFixture<IdentityApiFixture>
{
    private const string Argument = "--bootstrap-admin";
    private const string EmailKey = "PNMT_BOOTSTRAP_ADMIN_EMAIL";

    private const string NationalAdmins =
        "SELECT count(*) FROM access.role_assignment WHERE role = 'national-admin' AND revoked_at IS NULL";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ApiFixture Api => fixture.Api;

    [Fact]
    public async Task First_national_admin_is_created_once()
    {
        await RevokeNationalAdminsAsync();
        var email = KeycloakFixture.NewEmail();
        var second = KeycloakFixture.NewEmail();

        var (exitCode, output) = await RunAsync(email);
        var (refusedCode, refused) = await RunAsync(second);

        exitCode.ShouldBe(0, output);
        output.ShouldNotContain(email, Case.Insensitive);
        output.ShouldNotContain("Now listening");
        refusedCode.ShouldBe(1, refused);
        refused.ShouldContain("user.role-already-assigned");
        refused.ShouldNotContain(second, Case.Insensitive);
        (await CountAsync(NationalAdmins)).ShouldBe(1);
        (await keycloak.AdminGetAsync("/users?exact=true&email=" + Uri.EscapeDataString(second)))
            .GetArrayLength().ShouldBe(0);
        (await keycloak.WaitForActionLinkAsync(email)).ShouldNotBeNull();
        await Poll.UntilNotNullAsync(async () => await CountAsync(
            "SELECT count(*) FROM audit.audit_entry WHERE action = 'access.bootstrap-admin' AND outcome = 'success'") > 0
            ? "audited"
            : null);
    }

    [Fact]
    public async Task Simultaneous_runs_create_one_national_admin()
    {
        await RevokeNationalAdminsAsync();

        var runs = await Task.WhenAll(RunAsync(KeycloakFixture.NewEmail()), RunAsync(KeycloakFixture.NewEmail()));

        runs.Select(r => r.ExitCode).Order().ToArray().ShouldBe([0, 1], string.Join("\n", runs.Select(r => r.Output)));
        (await CountAsync(NationalAdmins)).ShouldBe(1);
    }

    [Fact]
    public async Task Missing_email_creates_nothing()
    {
        var before = await CountAsync("SELECT count(*) FROM access.user_profile");

        var (exitCode, output) = await RunAsync(email: null);

        exitCode.ShouldBe(1, output);
        output.ShouldContain(EmailKey);
        (await CountAsync("SELECT count(*) FROM access.user_profile")).ShouldBe(before);
    }

    private Task<(int ExitCode, string Output)> RunAsync(string? email)
    {
        var settings = new Dictionary<string, string?>(Api.Settings, StringComparer.Ordinal) { [EmailKey] = email };
        return ApiProcess.RunAsync(Argument, settings, Ct);
    }

    private async Task RevokeNationalAdminsAsync() => await AccessSeed.ExecuteAsync(
        Api.Services, $"UPDATE access.role_assignment SET revoked_at = now() WHERE role = 'national-admin'");

    private async Task<long> CountAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(Api.Settings["ConnectionStrings:Pnmt"]);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        return (long)(await command.ExecuteScalarAsync(Ct))!;
    }
}
