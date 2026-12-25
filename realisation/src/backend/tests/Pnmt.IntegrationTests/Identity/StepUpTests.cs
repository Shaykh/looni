using System.Text.Json;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

namespace Pnmt.IntegrationTests.Identity;

/// <summary>Second facteur par élévation (D1).</summary>
[Trait("Category", "Integration")]
[Collection(KeycloakTestGroup.Name)]
public sealed class StepUpTests(KeycloakFixture keycloak)
{
    private const string LoginForm = "kc-form-login";
    private const string EnrolmentForm = "kc-totp-settings-form";
    private const string OtpForm = "kc-otp-login-form";

    [Fact]
    public async Task US009_reader_is_not_asked_for_a_second_factor()
    {
        var account = await keycloak.CreateAccountAsync();
        using var browser = new KeycloakBrowser(keycloak);

        var page = await browser.SignInAsync(await browser.AuthorizeAsync(), account);

        Acr(await browser.RedeemAsync(page)).ShouldBe("pwd");
    }

    [Fact]
    public async Task US009_validator_without_second_factor_must_enrol_totp_before_getting_mfa()
    {
        var account = await keycloak.CreateAccountAsync("validator");
        using var browser = new KeycloakBrowser(keycloak);

        var enrolment = await browser.SignInAsync(await browser.AuthorizeAsync("mfa"), account);
        enrolment.Callback.ShouldBeNull("aucun code avant l'enrôlement");
        enrolment.HasForm(EnrolmentForm).ShouldBeTrue(enrolment.Text);

        var (_, done) = await browser.EnrolTotpAsync(enrolment);
        var tokens = await browser.RedeemAsync(done);
        Acr(tokens).ShouldBe("mfa");

        var refreshed = await browser.RefreshAsync(tokens);
        Acr(refreshed).ShouldBe("mfa");
        Acr(await browser.RefreshAsync(refreshed)).ShouldBe("mfa");

        // La session reste au niveau 2 : une nouvelle demande sans acr_values ne la fait pas redescendre.
        Acr(await browser.RedeemAsync(await browser.AuthorizeAsync())).ShouldBe("mfa");
    }

    [Fact]
    public async Task Open_session_is_only_asked_for_the_otp()
    {
        var account = await keycloak.CreateAccountAsync("validator");
        var device = await KeycloakBrowser.EnrolNewDeviceAsync(keycloak, account);
        using var browser = new KeycloakBrowser(keycloak);

        // Sans acr_values : mot de passe seul, même pour un compte déjà enrôlé.
        var first = await browser.SignInAsync(await browser.AuthorizeAsync(), account);
        Acr(await browser.RedeemAsync(first)).ShouldBe("pwd");

        var challenge = await browser.AuthorizeAsync("mfa");
        challenge.HasForm(OtpForm).ShouldBeTrue(challenge.Text);
        challenge.HasInput("password").ShouldBeFalse();

        var done = await browser.SubmitAsync(challenge, OtpForm, ("otp", await device.NextCodeAsync()));
        var tokens = await browser.RedeemAsync(done);
        Acr(tokens).ShouldBe("mfa");
        Acr(await browser.RefreshAsync(tokens)).ShouldBe("mfa");
    }

    [Fact]
    public async Task US009_enrolled_account_must_give_its_otp_to_get_mfa()
    {
        var account = await keycloak.CreateAccountAsync("validator");
        var device = await KeycloakBrowser.EnrolNewDeviceAsync(keycloak, account);
        using var browser = new KeycloakBrowser(keycloak);

        var challenge = await browser.SignInAsync(await browser.AuthorizeAsync("mfa"), account);
        challenge.Callback.ShouldBeNull();
        challenge.HasForm(LoginForm).ShouldBeFalse();
        challenge.HasForm(EnrolmentForm).ShouldBeFalse("pas de second enrôlement");

        var refused = await browser.SubmitAsync(challenge, OtpForm, ("otp", "abcdef"));
        refused.Callback.ShouldBeNull();

        var done = await browser.SubmitAsync(refused, OtpForm, ("otp", await device.NextCodeAsync()));
        Acr(await browser.RedeemAsync(done)).ShouldBe("mfa");
    }

    [Fact]
    public async Task US009_a_password_only_session_cannot_add_a_second_factor_to_an_enrolled_account()
    {
        var account = await keycloak.CreateAccountAsync("validator");
        await KeycloakBrowser.EnrolNewDeviceAsync(keycloak, account);
        using var browser = new KeycloakBrowser(keycloak);
        await browser.RedeemAsync(await browser.SignInAsync(await browser.AuthorizeAsync(), account));

        var action = await browser.AuthorizeAsync("pwd&kc_action=CONFIGURE_TOTP");

        action.Callback.ShouldBeNull();
        action.HasForm(EnrolmentForm).ShouldBeFalse(action.Text);
        action.HasForm(OtpForm).ShouldBeTrue(action.Text);
    }

    private static string? Acr(JsonElement tokens) => KeycloakBrowser.Claims(tokens).GetProperty("acr").GetString();
}
