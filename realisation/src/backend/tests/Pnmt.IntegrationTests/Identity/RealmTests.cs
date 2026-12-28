using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

namespace Pnmt.IntegrationTests.Identity;

/// <summary>Contenu du realm tel que Keycloak l'a importé.</summary>
[Trait("Category", "Integration")]
[Collection(KeycloakTestGroup.Name)]
public sealed class RealmTests(KeycloakFixture keycloak)
{
    // Identifiant fixé dans le realm : le compte de service ne peut pas le rechercher (GET /clients : 403).
    private const string PnmtApiClientUuid = "8f0c2b6e-4d1a-4c57-9a3e-2b7d5e91c604";

    [Fact]
    public async Task Access_token_of_a_verified_account_carries_the_expected_claims()
    {
        var account = await keycloak.CreateAccountAsync();
        using var browser = new KeycloakBrowser(keycloak);

        var tokens = await browser.RedeemAsync(await browser.SignInAsync(await browser.AuthorizeAsync(), account));
        var claims = KeycloakBrowser.Claims(tokens);

        claims.GetProperty("sub").GetString().ShouldBe(account.Id);
        claims.GetProperty("email").GetString().ShouldBe(account.Email);
        claims.GetProperty("email_verified").GetBoolean().ShouldBeTrue();
        claims.GetProperty("acr").GetString().ShouldBe("pwd");
        // Sa variation déclenche l'affiliation automatique (RG-035).
        claims.GetProperty("auth_time").GetInt64().ShouldBeGreaterThan(0);
        Strings(claims.GetProperty("aud")).ShouldContain("pnmt-api", StringComparer.Ordinal);
        Strings(claims.GetProperty("resource_access").GetProperty("pnmt-api").GetProperty("roles"))
            .ShouldBe(["reader", "depositor"], ignoreOrder: true);
    }

    // REV-01-008 : le niveau 2 ne passe que par le TOTP ; aucune autre action ne permet d'enrôler un facteur.
    [Fact]
    public async Task Other_second_factor_enrolments_are_disabled()
    {
        var actions = (await keycloak.AdminGetAsync("/authentication/required-actions")).EnumerateArray()
            .ToDictionary(a => a.GetProperty("alias").GetString()!, a => a.GetProperty("enabled").GetBoolean(), StringComparer.Ordinal);

        actions["webauthn-register"].ShouldBeFalse();
        actions["webauthn-register-passwordless"].ShouldBeFalse();
        actions["CONFIGURE_RECOVERY_AUTHN_CODES"].ShouldBeFalse();
        actions["CONFIGURE_TOTP"].ShouldBeTrue();
        actions["UPDATE_PASSWORD"].ShouldBeTrue();
        actions["VERIFY_EMAIL"].ShouldBeTrue();
    }

    [Theory]
    [InlineData("webauthn-register")]
    [InlineData("webauthn-register-passwordless")]
    [InlineData("CONFIGURE_RECOVERY_AUTHN_CODES")]
    public async Task Disabled_enrolment_requested_by_a_signed_in_user_shows_no_page(string requested)
    {
        var account = await keycloak.CreateAccountAsync();
        using var browser = new KeycloakBrowser(keycloak);
        await browser.SignInAsync(await browser.AuthorizeAsync(), account);

        var page = await browser.AuthorizeAsync("pwd&kc_action=" + requested);

        page.Callback.ShouldNotBeNull(page.Text);
    }

    [Fact]
    public async Task Import_keeps_native_placeholders_and_substitutes_the_admin_client_secret()
    {
        var scopes = await keycloak.AdminGetAsync("/client-scopes");
        var claimNames = scopes.EnumerateArray()
            .Single(s => string.Equals(s.GetProperty("name").GetString(), "roles", StringComparison.Ordinal))
            .GetProperty("protocolMappers").EnumerateArray()
            .Select(m => m.GetProperty("config").TryGetProperty("claim.name", out var name) ? name.GetString() : null);
        claimNames.ShouldContain("resource_access.${client_id}.roles", StringComparer.Ordinal);

        // Obtenu avec la valeur de PNMT_KC_ADMIN_CLIENT_SECRET : la substitution a eu lieu.
        (await ServiceAccountTokenAsync()).ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task Admin_service_account_can_manage_users_and_nothing_else()
    {
        var token = await ServiceAccountTokenAsync();
        var realm = "/admin/realms/" + KeycloakFixture.Realm;

        using var created = await keycloak.SendAsync(HttpMethod.Post, realm + "/users", token, new { email = KeycloakFixture.NewEmail(), firstName = "Compte", lastName = "Fictif" });
        using var listed = await keycloak.SendAsync(HttpMethod.Get, realm + "/users", token);
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        listed.StatusCode.ShouldBe(HttpStatusCode.OK);

        foreach (var forbidden in new[] { "/clients", "/events", "/admin-events", "/authentication/flows" })
        {
            using var response = await keycloak.SendAsync(HttpMethod.Get, realm + forbidden, token);
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, forbidden);
        }

        using var updated = await keycloak.SendAsync(HttpMethod.Put, realm, token, new { displayName = "x" });
        updated.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var roles = KeycloakBrowser.Claims(JsonSerializer.SerializeToElement(new { access_token = token }))
            .GetProperty("resource_access").GetProperty("realm-management").GetProperty("roles");
        // query-groups vient de la composition native de view-users.
        Strings(roles).ShouldBe(["manage-users", "view-users", "query-users", "query-groups"], ignoreOrder: true);
    }

    [Fact]
    public async Task Admin_service_account_can_assign_an_api_role()
    {
        var account = await keycloak.CreateAccountAsync();
        var token = await ServiceAccountTokenAsync();
        var mappings = $"/admin/realms/{KeycloakFixture.Realm}/users/{account.Id}/role-mappings/clients/{PnmtApiClientUuid}";

        using var available = await keycloak.SendAsync(HttpMethod.Get, mappings + "/available", token);
        available.StatusCode.ShouldBe(HttpStatusCode.OK);
        var validator = (await available.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).EnumerateArray()
            .Single(r => string.Equals(r.GetProperty("name").GetString(), "validator", StringComparison.Ordinal));

        using var assigned = await keycloak.SendAsync(HttpMethod.Post, mappings, token, new[] { validator });
        assigned.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var browser = new KeycloakBrowser(keycloak);
        var tokens = await browser.RedeemAsync(await browser.SignInAsync(await browser.AuthorizeAsync(), account));
        Strings(KeycloakBrowser.Claims(tokens).GetProperty("resource_access").GetProperty("pnmt-api").GetProperty("roles"))
            .ShouldContain("validator", StringComparer.Ordinal);
    }

    [Fact]
    public async Task Built_in_flows_and_default_roles_survive_the_import()
    {
        var flows = (await keycloak.AdminGetAsync("/authentication/flows")).EnumerateArray()
            .Select(f => f.GetProperty("alias").GetString()).ToList();
        foreach (var alias in new[] { "browser-pnmt", "reset-credentials-pnmt", "browser", "direct grant", "registration", "reset credentials", "clients", "first broker login", "docker auth" })
        {
            flows.ShouldContain(alias, StringComparer.Ordinal);
        }

        var realm = await keycloak.AdminGetAsync(string.Empty);
        realm.GetProperty("browserFlow").GetString().ShouldBe("browser-pnmt");
        realm.GetProperty("registrationFlow").GetString().ShouldBe("registration");
        realm.GetProperty("directGrantFlow").GetString().ShouldBe("direct grant");
        realm.GetProperty("resetCredentialsFlow").GetString().ShouldBe("reset-credentials-pnmt");
        realm.GetProperty("clientAuthenticationFlow").GetString().ShouldBe("clients");

        var defaultRole = await keycloak.AdminGetAsync("/roles/default-roles-pnmt");
        var composites = (await keycloak.AdminGetAsync($"/roles-by-id/{defaultRole.GetProperty("id").GetString()}/composites"))
            .EnumerateArray().Select(r => r.GetProperty("name").GetString()).ToList();
        foreach (var role in new[] { "reader", "depositor", "offline_access", "view-profile", "manage-account" })
        {
            composites.ShouldContain(role, StringComparer.Ordinal);
        }
    }

    [Fact]
    public async Task Built_in_direct_grant_flow_still_authenticates()
    {
        var account = await keycloak.CreateAccountAsync();
        var clientId = "test-direct-grant-" + Guid.NewGuid().ToString("N");
        using var created = await keycloak.AdminAsync(HttpMethod.Post, "/clients", new
        {
            clientId,
            publicClient = true,
            directAccessGrantsEnabled = true,
            standardFlowEnabled = false,
        });
        created.EnsureSuccessStatusCode();

        var tokens = await keycloak.TokenAsync(KeycloakFixture.Realm, new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["grant_type"] = "password",
            ["client_id"] = clientId,
            ["username"] = account.Email,
            ["password"] = account.Password,
            ["scope"] = "openid",
        });

        KeycloakBrowser.Claims(tokens).GetProperty("sub").GetString().ShouldBe(account.Id);
    }

    [Fact]
    public async Task Events_are_kept_one_year()
    {
        var realm = await keycloak.AdminGetAsync(string.Empty);

        realm.GetProperty("eventsEnabled").GetBoolean().ShouldBeTrue();
        realm.GetProperty("eventsExpiration").GetInt64().ShouldBe(31_536_000);
        realm.GetProperty("adminEventsEnabled").GetBoolean().ShouldBeTrue();
    }

    // Les tests d'acr durent quelques secondes : seule la configuration dit s'il tient toute la session.
    [Fact]
    public async Task Step_up_levels_last_as_long_as_the_session()
    {
        var realm = await keycloak.AdminGetAsync(string.Empty);
        var executions = await keycloak.AdminGetAsync("/authentication/flows/browser-pnmt/executions");

        var maxAges = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var execution in executions.EnumerateArray()
            .Where(e => e.TryGetProperty("providerId", out var id) && string.Equals(id.GetString(), "conditional-level-of-authentication", StringComparison.Ordinal)))
        {
            var config = (await keycloak.AdminGetAsync("/authentication/config/" + execution.GetProperty("authenticationConfig").GetString()))
                .GetProperty("config");
            maxAges.Add(config.GetProperty("loa-condition-level").GetString()!, config.GetProperty("loa-max-age").GetString()!);
        }

        maxAges.Keys.ShouldBe(["1", "2"], ignoreOrder: true);
        maxAges.Values.ShouldAllBe(age => age == "28800");
        realm.GetProperty("ssoSessionMaxLifespan").GetInt32().ShouldBe(28_800);
    }

    [Fact]
    public async Task US009_lockout_starts_at_five_failures_and_lasts_from_1_to_15_minutes()
    {
        var realm = await keycloak.AdminGetAsync(string.Empty);

        realm.GetProperty("bruteForceProtected").GetBoolean().ShouldBeTrue();
        realm.GetProperty("permanentLockout").GetBoolean().ShouldBeFalse();
        realm.GetProperty("failureFactor").GetInt32().ShouldBe(5);
        realm.GetProperty("waitIncrementSeconds").GetInt32().ShouldBe(60);
        realm.GetProperty("maxFailureWaitSeconds").GetInt32().ShouldBe(900);
    }

    private async Task<string> ServiceAccountTokenAsync()
    {
        var tokens = await keycloak.TokenAsync(KeycloakFixture.Realm, new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = "pnmt-api-admin",
            ["client_secret"] = keycloak.AdminClientSecret,
        });

        return tokens.GetProperty("access_token").GetString()!;
    }

    private static IEnumerable<string> Strings(JsonElement value) =>
        value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray().Select(v => v.GetString()!)
            : [value.GetString()!];
}
