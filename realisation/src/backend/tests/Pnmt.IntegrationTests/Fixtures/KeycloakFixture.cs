using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Networks;

namespace Pnmt.IntegrationTests.Fixtures;

/// <summary>
/// Keycloak (realm et liste de mots de passe du dépôt) et Mailpit jetables. Demande Docker.
/// Les comptes et clients propres aux tests sont créés par l'API d'administration, jamais dans le realm.
/// </summary>
public sealed partial class KeycloakFixture : IAsyncLifetime
{
    public const string Realm = "pnmt";

    private const string KeycloakImage = "quay.io/keycloak/keycloak:26.8.4";
    private const string MailpitImage = "axllent/mailpit:v1.35.1";
    private const int KeycloakPort = 8080;
    private const int MailpitPort = 8025;
    private const string AdminUserName = "admin";

    private readonly string _adminPassword = RandomNumberGenerator.GetHexString(32);
    private readonly HttpClient _http = new();

    private INetwork? _network;
    private IContainer? _mailpit;
    private IContainer? _keycloak;

    /// <summary>Secret du client <c>pnmt-api-admin</c>, injecté à l'import du realm.</summary>
    public string AdminClientSecret { get; } = RandomNumberGenerator.GetHexString(40);

    public Uri BaseAddress => Address(_keycloak, KeycloakPort);

    private Uri MailpitAddress => Address(_mailpit, MailpitPort);

    public async ValueTask InitializeAsync()
    {
        var root = FindRepositoryRoot();

        _network = new NetworkBuilder().Build();
        await _network.CreateAsync();

        _mailpit = new ContainerBuilder(MailpitImage)
            .WithNetwork(_network)
            .WithNetworkAliases("mailpit")
            .WithPortBinding(MailpitPort, assignRandomHostPort: true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(
                request => request.ForPort(MailpitPort).ForPath("/readyz")))
            .Build();

        _keycloak = new ContainerBuilder(KeycloakImage)
            .WithNetwork(_network)
            .WithEnvironment("KC_BOOTSTRAP_ADMIN_USERNAME", AdminUserName)
            .WithEnvironment("KC_BOOTSTRAP_ADMIN_PASSWORD", _adminPassword)
            .WithEnvironment("PNMT_KC_ADMIN_CLIENT_SECRET", AdminClientSecret)
            .WithResourceMapping(
                FilePath.Of(Path.Combine(root, "docs/keycloak/realm-pnmt-dev.json")),
                DirectoryPath.Of("/opt/keycloak/data/import/"))
            .WithResourceMapping(
                FilePath.Of(Path.Combine(root, "docs/keycloak/password-blacklist.txt")),
                DirectoryPath.Of("/opt/keycloak/data/password-blacklists/"))
            .WithCommand("start-dev", "--import-realm")
            .WithPortBinding(KeycloakPort, assignRandomHostPort: true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(
                request => request.ForPort(KeycloakPort).ForPath("/realms/" + Realm)))
            .Build();

        await Task.WhenAll(_mailpit.StartAsync(), _keycloak.StartAsync());
    }

    public async ValueTask DisposeAsync()
    {
        _http.Dispose();

        if (_keycloak is not null)
        {
            await _keycloak.DisposeAsync();
        }

        if (_mailpit is not null)
        {
            await _mailpit.DisposeAsync();
        }

        if (_network is not null)
        {
            await _network.DisposeAsync();
        }
    }

    /// <summary>Compte au courriel vérifié, avec les rôles par défaut et les rôles applicatifs demandés.</summary>
    public async Task<TestAccount> CreateAccountAsync(params string[] roles)
    {
        var email = NewEmail();
        var password = NewPassword();

        using var created = await AdminAsync(HttpMethod.Post, "/users", new
        {
            username = email,
            email,
            emailVerified = true,
            enabled = true,
            firstName = "Compte",
            lastName = "Fictif",
            credentials = new[] { new { type = "password", value = password, temporary = false } },
        });
        created.EnsureSuccessStatusCode();
        var id = created.Headers.Location!.Segments[^1];

        if (roles.Length > 0)
        {
            var client = (await AdminGetAsync("/clients?clientId=pnmt-api"))[0].GetProperty("id").GetString();
            var representations = new List<JsonElement>();
            foreach (var role in roles)
            {
                representations.Add(await AdminGetAsync($"/clients/{client}/roles/{role}"));
            }

            using var mapped = await AdminAsync(HttpMethod.Post, $"/users/{id}/role-mappings/clients/{client}", representations);
            mapped.EnsureSuccessStatusCode();
        }

        return new TestAccount(id, email, password);
    }

    public static string NewEmail() => $"compte-{Guid.NewGuid():N}@demo.example";

    public static string NewPassword() => "Pw-" + RandomNumberGenerator.GetHexString(24, lowercase: true);

    /// <summary>Requête d'administration avec le compte d'amorçage (realm <c>master</c>).</summary>
    public async Task<HttpResponseMessage> AdminAsync(HttpMethod method, string path, object? body = null)
    {
        var token = await TokenAsync("master", new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["grant_type"] = "password",
            ["client_id"] = "admin-cli",
            ["username"] = AdminUserName,
            ["password"] = _adminPassword,
        });

        return await SendAsync(method, $"/admin/realms/{Realm}{path}", token.GetProperty("access_token").GetString()!, body);
    }

    public async Task<JsonElement> AdminGetAsync(string path)
    {
        using var response = await AdminAsync(HttpMethod.Get, path);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string bearer, object? body = null)
    {
        using var request = new HttpRequestMessage(method, new Uri(BaseAddress, path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await _http.SendAsync(request);
    }

    public async Task<JsonElement> TokenAsync(string realm, IReadOnlyDictionary<string, string> form)
    {
        using var content = new FormUrlEncodedContent(form);
        using var response = await _http.PostAsync(
            new Uri(BaseAddress, $"/realms/{realm}/protocol/openid-connect/token"), content);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return response.IsSuccessStatusCode
            ? json
            : throw new InvalidOperationException($"Token request refused ({(int)response.StatusCode}): {json}");
    }

    /// <summary>Attend le courriel adressé à <paramref name="email"/> et renvoie son lien d'action Keycloak.</summary>
    public async Task<Uri> WaitForActionLinkAsync(string email)
    {
        var link = await Poll.UntilNotNullAsync(async () =>
        {
            var found = await _http.GetFromJsonAsync<JsonElement>(new Uri(
                MailpitAddress, "/api/v1/search?limit=1&query=" + Uri.EscapeDataString($"to:\"{email}\"")));
            var newest = found.GetProperty("messages").EnumerateArray().FirstOrDefault();
            if (newest.ValueKind == JsonValueKind.Undefined)
            {
                return null;
            }

            // Mailpit rend le corps texte déjà décodé.
            var message = await _http.GetFromJsonAsync<JsonElement>(
                new Uri(MailpitAddress, "/api/v1/message/" + newest.GetProperty("ID").GetString()));
            var url = ActionLinkRegex().Match(message.GetProperty("Text").GetString()!);
            return url.Success ? new Uri(url.Value) : null;
        });

        return link;
    }

    private static Uri Address(IContainer? container, int port)
    {
        var started = container ?? throw new InvalidOperationException("The container is not started.");
        return new Uri($"http://{started.Hostname}:{started.GetMappedPublicPort(port)}");
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "docs/keycloak/realm-pnmt-dev.json")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("docs/keycloak/realm-pnmt-dev.json not found above the test directory.");
    }

    [GeneratedRegex("""https?://[^\s"<>]+/login-actions/action-token\?[^\s"<>]+""", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ActionLinkRegex();
}
