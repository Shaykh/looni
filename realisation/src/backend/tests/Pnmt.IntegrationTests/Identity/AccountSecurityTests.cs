using System.Text.Json;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

namespace Pnmt.IntegrationTests.Identity;

/// <summary>Inscription, blocage après échecs et réinitialisation (RG-020 à RG-022, H4).</summary>
[Trait("Category", "Integration")]
[Collection(KeycloakTestGroup.Name)]
public sealed class AccountSecurityTests(KeycloakFixture keycloak)
{
    private const string LoginForm = "kc-form-login";
    private const string RegisterForm = "kc-register-form";
    private const string ResetForm = "kc-reset-password-form";
    private const string NewPasswordForm = "kc-passwd-update-form";
    private const string EnrolmentForm = "kc-totp-settings-form";
    private const string OtpForm = "kc-otp-login-form";
    private static readonly string[] UpdatePassword = ["UPDATE_PASSWORD"];

    // Keycloak verrouille aussi deux échecs espacés de moins de quickLoginCheckMilliSeconds (1 s) :
    // sans cet espacement, on ne mesurerait pas le seuil de 5 échecs.
    private static readonly TimeSpan BetweenFailures = TimeSpan.FromMilliseconds(1100);

    // Keycloak 26.8 avec verifyEmail : le formulaire d'inscription ne demande pas de mot de passe ;
    // il est choisi après le clic sur le lien envoyé par courriel, et la politique s'applique là.
    [Fact]
    public async Task US008_registration_refuses_an_8_character_password_and_shows_the_rule()
    {
        using var browser = new KeycloakBrowser(keycloak);
        var (email, form) = await RegisterAsync(browser);

        var refused = await ChoosePasswordAsync(browser, form, "Ab1-xy2z");

        refused.Callback.ShouldBeNull();
        refused.HasForm(NewPasswordForm).ShouldBeTrue(refused.Text);
        refused.Text.ShouldContain("12");
        await ShouldHaveNoPasswordAsync(email);
    }

    [Theory]
    [InlineData("qwertyuiop12")]
    [InlineData("QwertyUiop12")]
    public async Task US008_registration_refuses_a_blacklisted_password_whatever_its_case(string password)
    {
        using var browser = new KeycloakBrowser(keycloak);
        var (email, form) = await RegisterAsync(browser);

        var refused = await ChoosePasswordAsync(browser, form, password);

        refused.Callback.ShouldBeNull();
        refused.HasForm(NewPasswordForm).ShouldBeTrue(refused.Text);
        refused.Text.ShouldContain("ce mot de passe n'est pas autorisé");
        await ShouldHaveNoPasswordAsync(email);
    }

    [Fact]
    public async Task US008_registration_refuses_the_email_as_password()
    {
        using var browser = new KeycloakBrowser(keycloak);
        var (email, form) = await RegisterAsync(browser);

        var refused = await ChoosePasswordAsync(browser, form, email);

        refused.Callback.ShouldBeNull();
        refused.HasForm(NewPasswordForm).ShouldBeTrue(refused.Text);
        await ShouldHaveNoPasswordAsync(email);
    }

    [Fact]
    public async Task US008_registration_verifies_the_email_and_grants_reader_and_depositor()
    {
        using var browser = new KeycloakBrowser(keycloak);
        var (_, form) = await RegisterAsync(browser);

        var done = await ChoosePasswordAsync(browser, form, KeycloakFixture.NewPassword());

        var claims = KeycloakBrowser.Claims(await browser.RedeemAsync(done));
        claims.GetProperty("email_verified").GetBoolean().ShouldBeTrue();
        claims.GetProperty("resource_access").GetProperty("pnmt-api").GetProperty("roles")
            .EnumerateArray().Select(r => r.GetString()).ShouldBe(["reader", "depositor"], ignoreOrder: true);
    }

    [Fact]
    public async Task US009_four_failures_do_not_lock_the_account()
    {
        var account = await keycloak.CreateAccountAsync();
        using var browser = new KeycloakBrowser(keycloak);
        var page = await FailAsync(browser, account, attempts: 4);

        var done = await browser.SignInAsync(page, account);

        done.Callback.ShouldNotBeNull(done.Text);
    }

    [Fact]
    public async Task US009_account_is_locked_after_five_failures_and_the_event_is_recorded()
    {
        var account = await keycloak.CreateAccountAsync();
        using var browser = new KeycloakBrowser(keycloak);
        var page = await FailAsync(browser, account, attempts: 5);

        var done = await browser.SignInAsync(page, account);

        done.Callback.ShouldBeNull("le bon mot de passe est refusé pendant le blocage");
        var status = await keycloak.AdminGetAsync("/attack-detection/brute-force/users/" + account.Id);
        status.GetProperty("disabled").GetBoolean().ShouldBeTrue();

        var errors = await Poll.UntilNotNullAsync(async () =>
        {
            var events = await keycloak.AdminGetAsync($"/events?user={account.Id}&max=50");
            var found = events.EnumerateArray()
                .Where(e => e.TryGetProperty("error", out _))
                .Select(e => e.GetProperty("error").GetString()!)
                .ToList();
            return found.Contains("user_temporarily_disabled", StringComparer.Ordinal) ? found : null;
        });
        errors.Count(e => string.Equals(e, "invalid_user_credentials", StringComparison.Ordinal)).ShouldBe(5);
    }

    [Fact]
    public async Task US010_reset_request_shows_the_same_message_for_known_and_unknown_email()
    {
        var account = await keycloak.CreateAccountAsync();

        var known = await RequestResetAsync(account.Email);
        var unknown = await RequestResetAsync(KeycloakFixture.NewEmail());

        unknown.Text.ShouldBe(known.Text);
        unknown.Status.ShouldBe(known.Status);
    }

    [Fact]
    public async Task US010_reset_link_lasts_30_minutes_and_works_only_once()
    {
        var account = await keycloak.CreateAccountAsync();
        await RequestResetAsync(account.Email);
        var link = await keycloak.WaitForActionLinkAsync(account.Email);
        Lifetime(link).ShouldBe(TimeSpan.FromMinutes(30));

        using var browser = new KeycloakBrowser(keycloak);
        var form = await browser.GetAsync(link);
        form.HasForm(NewPasswordForm).ShouldBeTrue(form.Text);
        var password = KeycloakFixture.NewPassword();
        var done = await browser.SubmitAsync(form, NewPasswordForm, ("password-new", password), ("password-confirm", password));
        done.HasForm(NewPasswordForm).ShouldBeFalse(done.Text);

        using var other = new KeycloakBrowser(keycloak);
        var reused = await other.GetAsync(link);
        reused.HasForm(NewPasswordForm).ShouldBeFalse(reused.Text);
        reused.Callback.ShouldBeNull();
        reused.Status.ShouldBe(System.Net.HttpStatusCode.BadRequest);
    }

    // RG-019 et RG-021 : le lien ne change que le mot de passe. La demande part d'une autorisation avec ou sans
    // acr_values=mfa : dans les deux cas la session issue du lien reste sous le niveau 2.
    [Theory]
    [InlineData(null)]
    [InlineData("mfa")]
    public async Task US010_password_reset_never_replaces_an_enrolled_second_factor(string? acrValues)
    {
        var account = await keycloak.CreateAccountAsync("validator");
        var device = await KeycloakBrowser.EnrolNewDeviceAsync(keycloak, account);
        var factors = await SecondFactorsAsync(account);
        factors.Count.ShouldBe(1);

        using var browser = new KeycloakBrowser(keycloak);
        var password = KeycloakFixture.NewPassword();
        var done = await ResetPasswordAsync(browser, account, password, acrValues);

        done.HasForm(EnrolmentForm).ShouldBeFalse(done.Text);
        Acr(await browser.RedeemAsync(done)).ShouldNotBe("mfa", StringComparer.Ordinal);

        // La session ouverte par le lien ne permet pas non plus d'ajouter un facteur.
        var action = await browser.AuthorizeAsync("pwd&kc_action=CONFIGURE_TOTP");
        action.Callback.ShouldBeNull();
        action.HasForm(EnrolmentForm).ShouldBeFalse(action.Text);
        var reauthenticated = await browser.SignInAsync(action, account, password);
        reauthenticated.HasForm(EnrolmentForm).ShouldBeFalse(reauthenticated.Text);
        reauthenticated.HasForm(OtpForm).ShouldBeTrue(reauthenticated.Text);
        (await SecondFactorsAsync(account)).ShouldBe(factors);

        using var later = new KeycloakBrowser(keycloak);
        var challenge = await later.SignInAsync(await later.AuthorizeAsync("mfa"), account, password);
        challenge.Callback.ShouldBeNull("le second facteur d'origine est exigé");
        challenge.HasForm(EnrolmentForm).ShouldBeFalse(challenge.Text);
        challenge.HasForm(OtpForm).ShouldBeTrue(challenge.Text);

        var signedIn = await later.SubmitAsync(challenge, OtpForm, ("otp", await device.NextCodeAsync()));
        Acr(await later.RedeemAsync(signedIn)).ShouldBe("mfa");
    }

    [Fact]
    public async Task US010_password_reset_changes_the_password_of_an_account_without_second_factor()
    {
        var account = await keycloak.CreateAccountAsync();
        using var browser = new KeycloakBrowser(keycloak);
        var password = KeycloakFixture.NewPassword();

        var done = await ResetPasswordAsync(browser, account, password);

        Acr(await browser.RedeemAsync(done)).ShouldNotBe("mfa", StringComparer.Ordinal);
        (await SecondFactorsAsync(account)).ShouldBeEmpty();

        using var former = new KeycloakBrowser(keycloak);
        var refused = await former.SignInAsync(await former.AuthorizeAsync(), account);
        refused.Callback.ShouldBeNull();

        using var later = new KeycloakBrowser(keycloak);
        var signedIn = await later.SignInAsync(await later.AuthorizeAsync(), account, password);
        Acr(await later.RedeemAsync(signedIn)).ShouldBe("pwd");
    }

    [Fact]
    public async Task Activation_link_sent_by_an_administrator_lasts_72_hours()
    {
        var account = await keycloak.CreateAccountAsync();

        using var sent = await keycloak.AdminAsync(HttpMethod.Put, $"/users/{account.Id}/execute-actions-email", UpdatePassword);
        sent.EnsureSuccessStatusCode();

        Lifetime(await keycloak.WaitForActionLinkAsync(account.Email)).ShouldBe(TimeSpan.FromHours(72));
    }

    /// <summary>Durée de vie portée par le jeton d'action du lien.</summary>
    private static TimeSpan Lifetime(Uri link)
    {
        var key = link.Query.TrimStart('?').Split('&').Single(p => p.StartsWith("key=", StringComparison.Ordinal))[4..];
        var claims = KeycloakBrowser.Claims(JsonSerializer.SerializeToElement(new { access_token = key }));
        return TimeSpan.FromSeconds(claims.GetProperty("exp").GetInt64() - claims.GetProperty("iat").GetInt64());
    }

    /// <summary>Inscription puis vérification du courriel ; renvoie la page de choix du mot de passe.</summary>
    private async Task<(string Email, KeycloakPage PasswordForm)> RegisterAsync(KeycloakBrowser browser)
    {
        var email = KeycloakFixture.NewEmail();
        var login = await browser.AuthorizeAsync();
        var form = await browser.GetAsync(login.Link("login-actions/registration"));
        var sent = await browser.SubmitAsync(form, RegisterForm, ("firstName", "Compte"), ("lastName", "Fictif"), ("email", email));
        sent.Callback.ShouldBeNull("aucun code avant la vérification du courriel");

        var page = await browser.GetAsync(await keycloak.WaitForActionLinkAsync(email));
        if (!page.HasForm(NewPasswordForm))
        {
            // Page intermédiaire « cliquez pour continuer ».
            page = await browser.GetAsync(page.Link("login-actions/"));
        }

        page.HasForm(NewPasswordForm).ShouldBeTrue(page.Text);
        return (email, page);
    }

    private static Task<KeycloakPage> ChoosePasswordAsync(KeycloakBrowser browser, KeycloakPage form, string password) =>
        browser.SubmitAsync(form, NewPasswordForm, ("password-new", password), ("password-confirm", password));

    private async Task ShouldHaveNoPasswordAsync(string email)
    {
        var id = (await FindUsersAsync(email)).Single().GetProperty("id").GetString();
        var credentials = await keycloak.AdminGetAsync($"/users/{id}/credentials");
        credentials.EnumerateArray().ShouldBeEmpty();
    }

    private async Task<IReadOnlyList<JsonElement>> FindUsersAsync(string email) =>
        [.. (await keycloak.AdminGetAsync("/users?exact=true&email=" + Uri.EscapeDataString(email))).EnumerateArray()];

    private async Task<KeycloakPage> FailAsync(KeycloakBrowser browser, TestAccount account, int attempts)
    {
        var page = await browser.AuthorizeAsync();
        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            page = await browser.SignInAsync(page, account, password: "mauvais-mot-de-passe");
            page.HasForm(LoginForm).ShouldBeTrue(page.Text);

            // Le comptage des échecs est asynchrone côté Keycloak.
            var expected = attempt;
            await Poll.UntilNotNullAsync(async () =>
            {
                var status = await keycloak.AdminGetAsync("/attack-detection/brute-force/users/" + account.Id);
                return status.GetProperty("numFailures").GetInt32() >= expected ? "counted" : null;
            });
            await Task.Delay(BetweenFailures);
        }

        return page;
    }

    private async Task<KeycloakPage> RequestResetAsync(string email)
    {
        using var browser = new KeycloakBrowser(keycloak);
        return await RequestResetAsync(browser, email);
    }

    private static async Task<KeycloakPage> RequestResetAsync(KeycloakBrowser browser, string email, string? acrValues = null)
    {
        var login = await browser.AuthorizeAsync(acrValues);
        var form = await browser.GetAsync(login.Link("login-actions/reset-credentials"));
        return await browser.SubmitAsync(form, ResetForm, ("username", email));
    }

    /// <summary>« Mot de passe oublié », puis lien reçu et nouveau mot de passe, dans le même navigateur.</summary>
    private async Task<KeycloakPage> ResetPasswordAsync(KeycloakBrowser browser, TestAccount account, string password, string? acrValues = null)
    {
        await RequestResetAsync(browser, account.Email, acrValues);
        var form = await browser.GetAsync(await keycloak.WaitForActionLinkAsync(account.Email));
        form.HasForm(EnrolmentForm).ShouldBeFalse(form.Text);
        form.HasForm(NewPasswordForm).ShouldBeTrue(form.Text);

        return await ChoosePasswordAsync(browser, form, password);
    }

    private async Task<IReadOnlyList<string>> SecondFactorsAsync(TestAccount account)
    {
        var credentials = await keycloak.AdminGetAsync($"/users/{account.Id}/credentials");
        return [.. credentials.EnumerateArray()
            // « password » et « password-history » (passwordHistory) ne sont pas des facteurs.
            .Where(c => !c.GetProperty("type").GetString()!.StartsWith("password", StringComparison.Ordinal))
            .Select(c => c.GetProperty("id").GetString()!)];
    }

    private static string? Acr(JsonElement tokens) => KeycloakBrowser.Claims(tokens).GetProperty("acr").GetString();
}
