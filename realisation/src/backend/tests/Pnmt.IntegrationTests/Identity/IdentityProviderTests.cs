using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Pnmt.Infrastructure.Common.Identity;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

namespace Pnmt.IntegrationTests.Identity;

/// <summary>Administration des comptes contre un Keycloak réel (D3, US-006, US-007).</summary>
[Trait("Category", "Integration")]
[Collection(KeycloakTestGroup.Name)]
public sealed class IdentityProviderTests(KeycloakFixture keycloak, IdentityApiFixture fixture)
    : IClassFixture<IdentityApiFixture>
{
    private const string Users = "/api/backoffice/v1/users";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ApiFixture Api => fixture.Api;

    [Fact]
    public async Task Activation_email_leads_to_the_password_then_the_second_factor()
    {
        using var national = await NationalAsync();
        var (email, _) = await CreateAsync(national, Role.NationalAdmin);

        var link = await keycloak.WaitForActionLinkAsync(email);

        Lifetime(link).ShouldBe(TimeSpan.FromHours(72));
        using var browser = new KeycloakBrowser(keycloak);
        var password = KeycloakFixture.NewPassword();
        var enrolment = await ActivateAsync(browser, link, password);
        enrolment.HasForm("kc-totp-settings-form").ShouldBeTrue(enrolment.Text);
        var (_, done) = await browser.EnrolTotpAsync(enrolment);
        done.HasForm("kc-totp-settings-form").ShouldBeFalse(done.Text);
        var account = await FindAsync(email);
        account.GetProperty("enabled").GetBoolean().ShouldBeTrue();
        account.GetProperty("emailVerified").GetBoolean().ShouldBeTrue();
        (await RolesAsync(account)).ShouldBe([Role.NationalAdmin, Role.Reader], ignoreOrder: true);
    }

    [Fact]
    public async Task US007_Suspended_account_cannot_sign_in()
    {
        using var national = await NationalAsync();
        var (email, userId) = await CreateAsync(national, Role.Reader);
        var password = KeycloakFixture.NewPassword();
        using (var activation = new KeycloakBrowser(keycloak))
        {
            await ActivateAsync(activation, await keycloak.WaitForActionLinkAsync(email), password);
        }

        var id = (await FindAsync(email)).GetProperty("id").GetString()!;
        var account = new TestAccount(id, email, password);
        using var browser = new KeycloakBrowser(keycloak);
        var signedIn = await browser.SignInAsync(await browser.AuthorizeAsync(), account);
        var tokens = await browser.RedeemAsync(signedIn);

        using var suspended = await Access.AccessApiFixture.UpdateAsync(national, userId, new { status = "suspended" });

        suspended.IsSuccessStatusCode.ShouldBeTrue();
        await Poll.UntilNotNullAsync(async () =>
            (await FindAsync(email)).GetProperty("enabled").GetBoolean() ? null : "disabled");
        await Poll.UntilNotNullAsync(async () =>
            (await keycloak.AdminGetAsync($"/users/{id}/sessions")).GetArrayLength() == 0 ? "closed" : null);
        await Should.ThrowAsync<InvalidOperationException>(() => browser.RefreshAsync(tokens));
        using var later = new KeycloakBrowser(keycloak);
        var refused = await later.SignInAsync(await later.AuthorizeAsync(), account);
        refused.Callback.ShouldBeNull("le compte suspendu ne se connecte plus");
    }

    [Fact]
    public async Task Provider_refuses_a_used_email_and_deletes_only_once_without_error()
    {
        await using var scope = Api.Services.CreateAsyncScope();
        var identity = scope.ServiceProvider.GetRequiredService<IIdentityProvider>();
        var existing = await keycloak.CreateAccountAsync();

        var duplicate = await identity.CreateUserAsync(new NewIdentity(existing.Email, "Compte Fictif"), Ct);
        var created = await identity.CreateUserAsync(new NewIdentity(KeycloakFixture.NewEmail(), "Fictif"), Ct);

        duplicate.Error.Code.ShouldBe("user.duplicate-email");
        var account = await keycloak.AdminGetAsync("/users/" + created.Value);
        account.GetProperty("enabled").GetBoolean().ShouldBeFalse();
        (await RolesAsync(account)).ShouldBeEmpty();
        (await identity.DeleteUserAsync(created.Value, Ct)).IsSuccess.ShouldBeTrue();
        (await identity.DeleteUserAsync(created.Value, Ct)).IsSuccess.ShouldBeTrue();
        using var gone = await keycloak.AdminAsync(HttpMethod.Get, "/users/" + created.Value);
        ((int)gone.StatusCode).ShouldBe(404);
    }

    private static TimeSpan Lifetime(Uri link)
    {
        var key = link.Query.TrimStart('?').Split('&').Single(p => p.StartsWith("key=", StringComparison.Ordinal))[4..];
        var claims = KeycloakBrowser.Claims(JsonSerializer.SerializeToElement(new { access_token = key }));
        return TimeSpan.FromSeconds(claims.GetProperty("exp").GetInt64() - claims.GetProperty("iat").GetInt64());
    }

    // Suit le lien d'activation jusqu'au choix du mot de passe et renvoie la page suivante.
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

    private async Task<HttpClient> NationalAsync()
    {
        var subject = Guid.NewGuid().ToString();
        await AccessSeed.AddUserAsync(Api.Services, subject, new SubjectAssignment(Role.NationalAdmin, ScopeUnitId: null));
        return Api.CreateClient(Api.Tokens.Create(subject, acr: "mfa"));
    }

    private static async Task<(string Email, Guid UserId)> CreateAsync(HttpClient client, string role)
    {
        var email = KeycloakFixture.NewEmail();
        using var response = await client.PostAsJsonAsync(
            Users, new { email, displayName = "Compte Fictif", roleAssignments = new[] { new { role } } }, Ct);
        var body = await response.Content.ReadAsStringAsync(Ct);
        ((int)response.StatusCode).ShouldBe(201, body);
        return (email, JsonSerializer.Deserialize<JsonElement>(body).GetProperty("id").GetGuid());
    }

    private async Task<JsonElement> FindAsync(string email) =>
        (await keycloak.AdminGetAsync("/users?exact=true&email=" + Uri.EscapeDataString(email)))[0];

    private async Task<IReadOnlyList<string>> RolesAsync(JsonElement account)
    {
        var client = "8f0c2b6e-4d1a-4c57-9a3e-2b7d5e91c604";
        var roles = await keycloak.AdminGetAsync(
            $"/users/{account.GetProperty("id").GetString()}/role-mappings/clients/{client}");
        return [.. roles.EnumerateArray().Select(r => r.GetProperty("name").GetString()!)];
    }
}
