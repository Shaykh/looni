using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

namespace Pnmt.IntegrationTests.Security;

/// <summary>Les neuf politiques de l'itération sur l'API réelle (Sécurité §6 et §13).</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class PolicyTests(SecurityApiFixture api) : IClassFixture<SecurityApiFixture>
{
    private const string Denied = "access.denied";
    private const string MfaRequired = "auth.mfa-required";
    private const string Allowed = SecurityResponses.Allowed;

    private static readonly string[] AllRoles =
    [
        Role.NationalAdmin, Role.InstitutionAdmin, Role.LibraryManager, Role.Validator, Role.DigitizationProvider,
        Role.Supervisor, Role.Depositor, Role.Reader,
    ];

    private static readonly string[] SensitiveRoles =
    [
        Role.NationalAdmin, Role.InstitutionAdmin, Role.LibraryManager, Role.Validator, Role.DigitizationProvider,
    ];

    // Recopie de Sécurité §6, indépendante du registre du code ; null : tout utilisateur authentifié (POL-003).
    private static readonly Dictionary<string, string[]?> Expected = new(StringComparer.Ordinal)
    {
        [Policies.Pol001] = [Role.NationalAdmin],
        [Policies.Pol002] = [Role.NationalAdmin, Role.InstitutionAdmin],
        [Policies.Pol003] = null,
        [Policies.Pol004] = [Role.NationalAdmin, Role.InstitutionAdmin],
        [Policies.Pol005] = [Role.NationalAdmin, Role.InstitutionAdmin],
        [Policies.Pol006] = [Role.NationalAdmin],
        [Policies.Pol007] = [Role.NationalAdmin, Role.InstitutionAdmin],
        [Policies.Pol008] = [Role.NationalAdmin, Role.InstitutionAdmin],
        [Policies.Pol034] = [Role.Reader],
    };

    [Fact]
    public Task Each_policy_refuses_unauthorised_roles() => ShouldAnswerAsync(
        acr: "mfa",
        (admitted, role) => admitted is null || admitted.Contains(role, StringComparer.Ordinal) ? Allowed : Denied);

    [Fact]
    public Task US009_Sensitive_role_without_mfa_is_refused() => ShouldAnswerAsync(
        acr: "pwd",
        (admitted, role) => admitted switch
        {
            null => Allowed,
            _ when !admitted.Contains(role, StringComparer.Ordinal) => Denied,
            _ => SensitiveRoles.Contains(role, StringComparer.Ordinal) ? MfaRequired : Allowed,
        });

    [Fact]
    public async Task US009_Non_sensitive_rights_remain_without_mfa()
    {
        var subject = Guid.NewGuid().ToString();
        await api.AddUserAsync(
            subject,
            new SubjectAssignment(Role.NationalAdmin, ScopeUnitId: null),
            new SubjectAssignment(Role.Reader, ScopeUnitId: null));
        using var client = api.CreateClient(api.Tokens.Create(subject));

        (await client.OutcomeAsync(SecurityEndpoints.Policy(Policies.Pol001))).ShouldBe(MfaRequired);
        (await client.OutcomeAsync(SecurityEndpoints.Policy(Policies.Pol034))).ShouldBe(Allowed);
    }

    [Fact]
    public async Task Anonymous_call_is_refused_as_problem_json()
    {
        using var client = api.CreateClient();

        foreach (var policy in SecurityEndpoints.Defined)
        {
            (await client.OutcomeAsync(SecurityEndpoints.Policy(policy))).ShouldBe("auth.required", policy);
        }
    }

    [Theory]
    [InlineData("mfa")]
    [InlineData("pwd")]
    public async Task Token_role_without_assignment_is_ignored(string acr)
    {
        var subject = Guid.NewGuid().ToString();
        await api.AddUserAsync(subject);
        using var withProfile = api.CreateClient(api.Tokens.Create(subject, AllRoles, acr));
        using var withoutProfile = api.CreateClient(api.Tokens.Create(roles: AllRoles, acr: acr));

        foreach (var policy in Expected.Where(entry => entry.Value is not null).Select(entry => entry.Key))
        {
            (await withProfile.OutcomeAsync(SecurityEndpoints.Policy(policy))).ShouldBe(Denied, policy);
            (await withoutProfile.OutcomeAsync(SecurityEndpoints.Policy(policy))).ShouldBe(Denied, policy);
        }
    }

    [Fact]
    public async Task US014_Provider_has_no_management_access()
    {
        var subject = Guid.NewGuid().ToString();
        await api.AddUserAsync(subject, new SubjectAssignment(Role.DigitizationProvider, Guid.CreateVersion7()));
        using var client = api.CreateClient(api.Tokens.Create(subject, acr: "mfa"));

        foreach (var policy in SecurityEndpoints.Defined.Except([Policies.Pol003, Policies.Pol034], StringComparer.Ordinal))
        {
            (await client.OutcomeAsync(SecurityEndpoints.Policy(policy))).ShouldBe(Denied, policy);
        }
    }

    [Theory]
    [InlineData("suspended", null)]
    [InlineData("disabled", null)]
    [InlineData("active", 0)]
    public async Task Suspended_disabled_or_expired_account_has_no_role_whatever_the_token(string status, int? endsInDays)
    {
        var subject = Guid.NewGuid().ToString();
        await api.AddUserAsync(subject, new SubjectAssignment(Role.NationalAdmin, ScopeUnitId: null));
        DateOnly? end = endsInDays is { } days ? DateOnly.FromDateTime(DateTime.UtcNow).AddDays(days) : null;
        await AccessSeed.ExecuteAsync(
            api.Services,
            $"UPDATE access.user_profile SET status = {status}, account_end_date = {end} WHERE external_id = {subject}");
        using var client = api.CreateClient(api.Tokens.Create(subject, AllRoles, acr: "mfa"));

        (await client.OutcomeAsync(SecurityEndpoints.Policy(Policies.Pol001))).ShouldBe(Denied);
    }

    [Theory]
    [InlineData(-1, Denied)]
    [InlineData(0, Allowed)]
    public async Task Assignment_is_usable_through_its_end_date(int daysFromToday, string expected)
    {
        var subject = Guid.NewGuid().ToString();
        var user = await api.AddUserAsync(subject, new SubjectAssignment(Role.NationalAdmin, ScopeUnitId: null));
        var end = DateOnly.FromDateTime(api.Clock.GetUtcNow().UtcDateTime).AddDays(daysFromToday);
        await AccessSeed.ExecuteAsync(
            api.Services, $"UPDATE access.role_assignment SET end_date = {end} WHERE user_id = {user}");
        using var client = api.CreateClient(api.Tokens.Create(subject, acr: "mfa"));

        (await client.OutcomeAsync(SecurityEndpoints.Policy(Policies.Pol001))).ShouldBe(expected);
    }

    /// <summary>Un compte par rôle, chaque politique appliquée à chaque compte.</summary>
    private async Task ShouldAnswerAsync(string acr, Func<string[]?, string, string> expected)
    {
        var failures = new List<string>();
        foreach (var role in AllRoles)
        {
            var subject = Guid.NewGuid().ToString();
            Guid? scope = role is Role.NationalAdmin or Role.Reader ? null : Guid.CreateVersion7();
            await api.AddUserAsync(subject, new SubjectAssignment(role, scope));
            using var client = api.CreateClient(api.Tokens.Create(subject, acr: acr));

            foreach (var (policy, admitted) in Expected)
            {
                var outcome = await client.OutcomeAsync(SecurityEndpoints.Policy(policy));
                var wanted = expected(admitted, role);
                if (!string.Equals(outcome, wanted, StringComparison.Ordinal))
                {
                    failures.Add($"{policy} / {role}: {outcome} instead of {wanted}");
                }
            }
        }

        failures.ShouldBeEmpty(string.Join(Environment.NewLine, failures));
    }
}
