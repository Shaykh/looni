using Pnmt.IntegrationTests.Fixtures;

namespace Pnmt.IntegrationTests.Identity;

/// <summary>API réelle reliée au Keycloak réel de la collection, avec sa propre plateforme.</summary>
public sealed class IdentityApiFixture(KeycloakFixture keycloak) : IAsyncLifetime
{
    // Identifiant fixé dans le realm de développement.
    private const string ApiClientUuid = "8f0c2b6e-4d1a-4c57-9a3e-2b7d5e91c604";

    private readonly PlatformContainersFixture _containers = new();
    private Host? _host;

    public ApiFixture Api => _host ?? throw new InvalidOperationException("The API is not started.");

    public async ValueTask InitializeAsync()
    {
        await _containers.InitializeAsync();
        _host = new Host(_containers, keycloak);
        await _host.InitializeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_host is not null)
        {
            await _host.DisposeAsync();
        }

        await _containers.DisposeAsync();
    }

    private sealed class Host(PlatformContainersFixture containers, KeycloakFixture keycloak) : ApiFixture(containers)
    {
        protected override async Task<IReadOnlyDictionary<string, string?>> CreateSettingsAsync() =>
            new Dictionary<string, string?>(await base.CreateSettingsAsync(), StringComparer.Ordinal)
            {
                ["Pnmt:Identity:BaseUrl"] = keycloak.BaseAddress.ToString(),
                ["Pnmt:Identity:Realm"] = KeycloakFixture.Realm,
                ["Pnmt:Identity:AdminClientId"] = "pnmt-api-admin",
                ["Pnmt:Identity:AdminClientSecret"] = keycloak.AdminClientSecret,
                ["Pnmt:Identity:ApiClientUuid"] = ApiClientUuid,
            };
    }
}
