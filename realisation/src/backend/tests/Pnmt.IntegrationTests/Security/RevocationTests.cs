using System.Diagnostics;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pnmt.Access.Application.Subjects;
using Pnmt.Access.Infrastructure;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

namespace Pnmt.IntegrationTests.Security;

/// <summary>
/// Effet d'un changement d'habilitation (D4, US-007) avec Valkey réel et deux instances de l'API, chacune avec son
/// cache en mémoire. Le temps est avancé par <see cref="TestClock"/>, sans attente réelle.
/// </summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class RevocationTests(SecurityApiFixture api) : IClassFixture<SecurityApiFixture>
{
    private const string Denied = "access.denied";
    private const string Allowed = SecurityResponses.Allowed;

    private static readonly string Restricted = SecurityEndpoints.Policy(Policies.Pol002);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task US007_Revocation_takes_effect_within_sixty_seconds()
    {
        var (subject, token) = await AdministratorAsync();
        await using var other = api.StartApi();
        using var first = api.CreateClient(token);
        using var second = Client(other, token);
        (await first.OutcomeAsync(Restricted)).ShouldBe(Allowed);

        // Aucune invalidation : le pire cas.
        await RevokeAsync(subject);

        api.Clock.Advance(TimeSpan.FromSeconds(9));
        (await first.OutcomeAsync(Restricted)).ShouldBe(Allowed);

        // La mémoire a expiré : les deux instances lisent l'ancienne valeur dans Valkey, la seconde sans l'avoir
        // jamais lue en base. Elle est donc bien partagée.
        api.Clock.Advance(TimeSpan.FromSeconds(36));
        (await first.OutcomeAsync(Restricted)).ShouldBe(Allowed);
        (await second.OutcomeAsync(Restricted)).ShouldBe(Allowed);
        var ttl = await ValkeyAsync("pttl", "pnmt:subject:" + subject);
        long.Parse(ttl, System.Globalization.CultureInfo.InvariantCulture).ShouldBeInRange(1, 50_000);

        // 51 s : les copies en mémoire relues de Valkey à 45 s n'ont pas gagné 10 s de plus.
        api.Clock.Advance(TimeSpan.FromSeconds(6));
        (await first.OutcomeAsync(Restricted)).ShouldBe(Denied);
        (await second.OutcomeAsync(Restricted)).ShouldBe(Denied);
    }

    [Fact]
    public async Task US007_Invalidation_reaches_an_instance_that_did_not_receive_it_within_ten_seconds()
    {
        var (subject, token) = await AdministratorAsync();
        await using var other = api.StartApi();
        using var first = api.CreateClient(token);
        using var second = Client(other, token);
        (await first.OutcomeAsync(Restricted)).ShouldBe(Allowed);
        (await second.OutcomeAsync(Restricted)).ShouldBe(Allowed);

        await RevokeAsync(subject);
        await api.Services.GetRequiredService<ISubjectCache>().InvalidateAsync(subject, Ct);

        (await first.OutcomeAsync(Restricted)).ShouldBe(Denied);
        (await second.OutcomeAsync(Restricted)).ShouldBe(Allowed);
        api.Clock.Advance(TimeSpan.FromSeconds(11));
        (await second.OutcomeAsync(Restricted)).ShouldBe(Denied);
    }

    [Fact]
    public async Task Cache_holds_identifiers_only()
    {
        var subject = Guid.NewGuid().ToString();
        var email = $"private-{Guid.NewGuid():N}@univ.test.invalid";
        using var client = api.CreateClient(api.Tokens.Create(subject, email: email));
        // La première requête crée le profil et le lit en base ; la seconde le met en cache.
        (await client.OutcomeAsync(SecurityEndpoints.Policy(Policies.Pol034))).ShouldBe(Allowed);
        (await client.OutcomeAsync(SecurityEndpoints.Policy(Policies.Pol034))).ShouldBe(Allowed);

        var keys = await ValkeyAsync("--scan", "--pattern", "*");
        var value = await ValkeyAsync("hgetall", "pnmt:subject:" + subject);

        keys.ShouldContain("pnmt:subject:" + subject);
        keys.ShouldNotContain("@");
        value.ShouldContain("depositor");
        value.ShouldNotContain(email);
        value.ShouldNotContain("private-");
    }

    [Fact]
    public async Task Unreachable_valkey_falls_back_to_the_database()
    {
        var valkey = await SecurityApiFixture.StartValkeyAsync();
        await using var _ = valkey;
        await using var host = api.StartApi(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["ConnectionStrings:Valkey"] = SecurityApiFixture.ConnectionString(valkey),
        });
        var (subject, token) = await AdministratorAsync();
        var (invalidated, invalidatedToken) = await AdministratorAsync();
        using var client = Client(host, token);
        using var other = Client(host, invalidatedToken);
        (await client.OutcomeAsync(Restricted)).ShouldBe(Allowed);
        (await other.OutcomeAsync(Restricted)).ShouldBe(Allowed);

        await valkey.StopAsync(Ct);

        // Pas de refus général : un compte jamais mis en cache passe par la base.
        var (_, newToken) = await AdministratorAsync();
        using var newcomer = Client(host, newToken);
        (await newcomer.OutcomeAsync(Restricted)).ShouldBe(Allowed);

        // L'invalidation ne lève pas, et agit tout de suite sur l'instance.
        await RevokeAsync(invalidated);
        await host.Services.GetRequiredService<ISubjectCache>().InvalidateAsync(invalidated, Ct);
        (await other.OutcomeAsync(Restricted)).ShouldBe(Denied);

        // Sans invalidation, l'ancien droit ne survit pas aux 10 s de la mémoire.
        await RevokeAsync(subject);
        api.Clock.Advance(TimeSpan.FromSeconds(11));
        (await client.OutcomeAsync(Restricted)).ShouldBe(Denied);
    }

    [Fact]
    public async Task US007_Load_overtaken_by_a_revocation_and_its_invalidation_is_refused_within_sixty_seconds()
    {
        var (subject, token) = await AdministratorAsync();
        using var client = api.CreateClient(token);
        Task<string> pending;

        // La lecture du sujet lit les affectations, puis attend sur les affiliations verrouillées.
        await using (var blocker = await LockAffiliationsAsync())
        {
            pending = client.OutcomeAsync(Restricted);
            await Poll.UntilNotNullAsync(async () => await WaitingOnAffiliationsAsync() ? "waiting" : null);
            await RevokeAsync(subject);
            await api.Services.GetRequiredService<ISubjectCache>().InvalidateAsync(subject, Ct);
        }

        // La lecture dépassée par la révocation a remis l'ancien droit en cache...
        (await pending).ShouldBe(Allowed);
        // ... qui ne survit pas à la garantie.
        api.Clock.Advance(TimeSpan.FromSeconds(60));
        (await client.OutcomeAsync(Restricted)).ShouldBe(Denied);
    }

    [Fact]
    public async Task US007_Subject_load_is_abandoned_before_ten_seconds()
    {
        var (subject, _) = await AdministratorAsync();
        var store = api.Services.GetRequiredService<SubjectStore>();
        await using var blocker = await LockAffiliationsAsync();
        var watch = Stopwatch.StartNew();

        await Should.ThrowAsync<OperationCanceledException>(() => store.LoadAsync(subject, Ct));

        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(10));
    }

    /// <summary>Verrou exclusif sur les affiliations, levé quand la connexion est libérée.</summary>
    private async Task<NpgsqlConnection> LockAffiliationsAsync()
    {
        var connection = new NpgsqlConnection(api.Settings["ConnectionStrings:Pnmt"] + ";Pooling=false");
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand("BEGIN; LOCK TABLE access.affiliation IN ACCESS EXCLUSIVE MODE", connection);
        await command.ExecuteNonQueryAsync(Ct);
        return connection;
    }

    private async Task<bool> WaitingOnAffiliationsAsync()
    {
        await using var connection = new NpgsqlConnection(api.Settings["ConnectionStrings:Pnmt"]);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM pg_locks WHERE relation = 'access.affiliation'::regclass AND NOT granted", connection);
        return (long)(await command.ExecuteScalarAsync(Ct))! > 0;
    }

    private static HttpClient Client(WebApplicationFactory<Program> host, string token)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return client;
    }

    private async Task<(string Subject, string Token)> AdministratorAsync()
    {
        var subject = Guid.NewGuid().ToString();
        await api.AddUserAsync(subject, new SubjectAssignment(Role.InstitutionAdmin, Guid.CreateVersion7()));
        return (subject, api.Tokens.Create(subject, acr: "mfa"));
    }

    private async Task RevokeAsync(string subject) =>
        (await AccessSeed.ExecuteAsync(
            api.Services,
            $"""
            UPDATE access.role_assignment SET revoked_at = now()
            WHERE user_id = (SELECT id FROM access.user_profile WHERE external_id = {subject})
            """)).ShouldBe(1);

    private async Task<string> ValkeyAsync(params string[] arguments)
    {
        var result = await api.Valkey.ExecAsync(["valkey-cli", .. arguments], Ct);
        result.ExitCode.ShouldBe(0, result.Stderr);
        return result.Stdout.Trim();
    }
}
