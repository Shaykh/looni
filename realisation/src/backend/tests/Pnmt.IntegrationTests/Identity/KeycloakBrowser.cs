using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Pnmt.IntegrationTests.Fixtures;

namespace Pnmt.IntegrationTests.Identity;

/// <summary>
/// Navigateur minimal sur les formulaires HTML de Keycloak. Les cookies sont tenus à la main : Keycloak les
/// marque <c>Secure</c> alors que le conteneur de test est servi en HTTP.
/// </summary>
internal sealed class KeycloakBrowser : IDisposable
{
    public const string ClientId = "pnmt-backoffice";
    private const string RedirectUri = "http://localhost:5173/callback";

    private readonly KeycloakFixture _keycloak;
    private readonly HttpClientHandler _handler = new() { UseCookies = false, AllowAutoRedirect = false };
    private readonly HttpClient _http;
    private readonly Dictionary<string, string> _cookies = new(StringComparer.Ordinal);
    private string _verifier = string.Empty;

    public KeycloakBrowser(KeycloakFixture keycloak)
    {
        _keycloak = keycloak;
        _http = new HttpClient(_handler);
    }

    /// <summary>Demande d'autorisation (code + PKCE) du back-office.</summary>
    public Task<KeycloakPage> AuthorizeAsync(string? acrValues = null)
    {
        _verifier = RandomNumberGenerator.GetHexString(64);
        var challenge = Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(_verifier)));
        var query = $"client_id={ClientId}&response_type=code&scope=openid&state={RandomNumberGenerator.GetHexString(16)}"
            + $"&redirect_uri={Uri.EscapeDataString(RedirectUri)}&code_challenge={challenge}&code_challenge_method=S256"
            + (acrValues is null ? string.Empty : "&acr_values=" + acrValues);

        return GetAsync(new Uri(_keycloak.BaseAddress, $"/realms/{KeycloakFixture.Realm}/protocol/openid-connect/auth?{query}"));
    }

    public Task<KeycloakPage> GetAsync(Uri address) => SendAsync(new HttpRequestMessage(HttpMethod.Get, address));

    public Task<KeycloakPage> SubmitAsync(KeycloakPage page, string formId, params (string Name, string Value)[] fields)
    {
        var action = page.FormAction(formId)
            ?? throw new InvalidOperationException($"Form '{formId}' not found on {page.Address.AbsolutePath}: {page.Text}");

        return SendAsync(new HttpRequestMessage(HttpMethod.Post, action)
        {
            Content = new FormUrlEncodedContent(fields.Select(f => KeyValuePair.Create(f.Name, f.Value))),
        });
    }

    public Task<KeycloakPage> SignInAsync(KeycloakPage page, TestAccount account, string? password = null) =>
        SubmitAsync(page, "kc-form-login", ("username", account.Email), ("password", password ?? account.Password), ("credentialId", string.Empty));

    /// <summary>Saisit dans le formulaire d'enrôlement le code d'une nouvelle application d'authentification.</summary>
    public async Task<(TotpDevice Device, KeycloakPage Done)> EnrolTotpAsync(KeycloakPage enrolment)
    {
        var secret = enrolment.Input("totpSecret");
        var device = new TotpDevice(secret);
        var done = await SubmitAsync(
            enrolment, "kc-totp-settings-form", ("totp", await device.NextCodeAsync()), ("totpSecret", secret), ("userLabel", "test"));

        return (device, done);
    }

    /// <summary>Enrôle un second facteur sur le compte, dans un navigateur à part.</summary>
    public static async Task<TotpDevice> EnrolNewDeviceAsync(KeycloakFixture keycloak, TestAccount account)
    {
        using var browser = new KeycloakBrowser(keycloak);
        var enrolment = await browser.SignInAsync(await browser.AuthorizeAsync("mfa"), account);
        var (device, done) = await browser.EnrolTotpAsync(enrolment);
        return done.Callback is null
            ? throw new InvalidOperationException($"TOTP enrolment failed: {done.Text}")
            : device;
    }

    /// <summary>Échange le code du retour contre les jetons.</summary>
    public Task<JsonElement> RedeemAsync(KeycloakPage page)
    {
        var callback = page.Callback
            ?? throw new InvalidOperationException($"No authorization code, Keycloak displays {page.Address.AbsolutePath}: {page.Text}");
        var code = callback.Query.TrimStart('?').Split('&')
            .Select(p => p.Split('=', 2))
            .Single(p => string.Equals(p[0], "code", StringComparison.Ordinal))[1];

        return _keycloak.TokenAsync(KeycloakFixture.Realm, new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["grant_type"] = "authorization_code",
            ["client_id"] = ClientId,
            ["code"] = Uri.UnescapeDataString(code),
            ["redirect_uri"] = RedirectUri,
            ["code_verifier"] = _verifier,
        });
    }

    public Task<JsonElement> RefreshAsync(JsonElement tokens) =>
        _keycloak.TokenAsync(KeycloakFixture.Realm, new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["grant_type"] = "refresh_token",
            ["client_id"] = ClientId,
            ["refresh_token"] = tokens.GetProperty("refresh_token").GetString()!,
        });

    public static JsonElement Claims(JsonElement tokens)
    {
        var payload = tokens.GetProperty("access_token").GetString()!.Split('.')[1];
        using var document = JsonDocument.Parse(Base64Url.DecodeFromChars(payload));
        return document.RootElement.Clone();
    }

    public void Dispose()
    {
        _http.Dispose();
        _handler.Dispose();
    }

    private async Task<KeycloakPage> SendAsync(HttpRequestMessage request)
    {
        var next = request;
        while (true)
        {
            using var current = next;
            if (_cookies.Count > 0)
            {
                current.Headers.Add("Cookie", string.Join("; ", _cookies.Select(c => c.Key + "=" + c.Value)));
            }

            using var response = await _http.SendAsync(current);
            StoreCookies(response);
            var address = current.RequestUri!;

            if (response.Headers.Location is not { } location)
            {
                return new KeycloakPage(response.StatusCode, await response.Content.ReadAsStringAsync(), address, null);
            }

            var target = new Uri(address, location);
            if (target.AbsoluteUri.StartsWith(RedirectUri, StringComparison.Ordinal))
            {
                return new KeycloakPage(response.StatusCode, string.Empty, address, target);
            }

            next = new HttpRequestMessage(HttpMethod.Get, target);
        }
    }

    private void StoreCookies(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var headers))
        {
            return;
        }

        foreach (var header in headers)
        {
            var parts = header.Split(';')[0].Split('=', 2);
            var expired = header.Contains("Max-Age=0", StringComparison.OrdinalIgnoreCase);
            if (expired || parts.Length < 2 || parts[1].Length == 0)
            {
                _cookies.Remove(parts[0]);
            }
            else
            {
                _cookies[parts[0]] = parts[1];
            }
        }
    }
}
