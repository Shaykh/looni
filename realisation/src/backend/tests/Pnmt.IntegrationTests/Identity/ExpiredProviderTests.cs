using System.Net.Http.Json;
using System.Text.Json;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

namespace Pnmt.IntegrationTests.Identity;

/// <summary>Échéance d'un compte prestataire contre un Keycloak réel (RG-023, US-014).</summary>
[Trait("Category", "Integration")]
[Collection(KeycloakTestGroup.Name)]
public sealed class ExpiredProviderTests(KeycloakFixture keycloak, IdentityApiFixture fixture)
    : IClassFixture<IdentityApiFixture>
{
    private const string Users = "/api/backoffice/v1/users";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ApiFixture Api => fixture.Api;

    [Fact]
    public async Task US014_Expired_provider_cannot_sign_in_any_more()
    {
        var subject = Guid.NewGuid().ToString();
        await AccessSeed.AddUserAsync(
            Api.Services, subject, new SubjectAssignment(Role.NationalAdmin, ScopeUnitId: null));
        using var national = Api.CreateClient(Api.Tokens.Create(subject, acr: "mfa"));
        var email = KeycloakFixture.NewEmail();
        using var response = await national.PostAsJsonAsync(
            Users,
            new { email, displayName = "Compte Fictif", roleAssignments = new[] { new { role = Role.Reader } } },
            Ct);
        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync(Ct));
        var userId = (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("id").GetGuid();
        var password = KeycloakFixture.NewPassword();
        using (var activation = new KeycloakBrowser(keycloak))
        {
            await ActivateAsync(activation, await keycloak.WaitForActionLinkAsync(email), password);
        }

        var id = (await FindAsync(email)).GetProperty("id").GetString()!;
        var account = new TestAccount(id, email, password);
        using var browser = new KeycloakBrowser(keycloak);
        var tokens = await browser.RedeemAsync(await browser.SignInAsync(await browser.AuthorizeAsync(), account));

        // Prestataire arrivé à sa date de fin ; le worker rattrape l'échéance à son démarrage.
        await AccessSeed.ExecuteAsync(
            Api.Services,
            $"""
             INSERT INTO access.role_assignment (id, user_id, role, scope_unit_id, granted_at)
             VALUES (gen_random_uuid(), {userId}, {Role.DigitizationProvider}, gen_random_uuid(), now())
             """);
        await AccessSeed.ExecuteAsync(
            Api.Services, $"UPDATE access.user_profile SET account_end_date = current_date WHERE id = {userId}");
        Api.StartWorker("background");

        await Poll.UntilNotNullAsync(async () =>
            (await FindAsync(email)).GetProperty("enabled").GetBoolean() ? null : "disabled");
        await Poll.UntilNotNullAsync(async () =>
            (await keycloak.AdminGetAsync($"/users/{id}/sessions")).GetArrayLength() == 0 ? "closed" : null);
        await Should.ThrowAsync<InvalidOperationException>(() => browser.RefreshAsync(tokens));
        using var later = new KeycloakBrowser(keycloak);
        var refused = await later.SignInAsync(await later.AuthorizeAsync(), account);
        refused.Callback.ShouldBeNull("le prestataire échu ne se connecte plus");
    }

    private static async Task<KeycloakPage> ActivateAsync(KeycloakBrowser browser, Uri link, string password)
    {
        const string NewPasswordForm = "kc-passwd-update-form";
        var page = await browser.GetAsync(link);
        if (!page.HasForm(NewPasswordForm))
        {
            // Page intermédiaire « cliquez pour continuer ».
            page = await browser.GetAsync(page.Link("login-actions/"));
        }

        page.HasForm(NewPasswordForm).ShouldBeTrue(page.Text);
        return await browser.SubmitAsync(page, NewPasswordForm, ("password-new", password), ("password-confirm", password));
    }

    private async Task<JsonElement> FindAsync(string email) =>
        (await keycloak.AdminGetAsync("/users?exact=true&email=" + Uri.EscapeDataString(email)))[0];
}
