extern alias workers;

using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using workers::Pnmt.Workers;

namespace Pnmt.IntegrationTests.Fixtures;

/// <summary>
/// API réelle sur les conteneurs de la collection <see cref="ApiTestGroup"/> : base neuve migrée par
/// <c>Pnmt.Api --migrate</c>, jetons signés par une clé de test. Chaque classe de test a sa base et son
/// virtual host RabbitMQ : aucune donnée ne passe d'une classe à l'autre.
/// </summary>
/// <remarks>
/// Usage : <c>[Collection(ApiTestGroup.Name)] class XTests(ApiFixture api) : IClassFixture&lt;ApiFixture&gt;</c>.
/// Une classe dérivée ajoute des services (<see cref="ConfigureServices"/>).
/// </remarks>
public class ApiFixture(PlatformContainersFixture containers) : IAsyncLifetime
{
    public const string AllowedOrigin = "https://backoffice.test.invalid";

    private readonly List<IAsyncDisposable> _hosts = [];
    private WebApplicationFactory<Program>? _api;
    private IReadOnlyDictionary<string, string?>? _settings;

    public TestTokenIssuer Tokens { get; } = new();

    /// <summary>Configuration des hôtes de cette classe.</summary>
    public IReadOnlyDictionary<string, string?> Settings =>
        _settings ?? throw new InvalidOperationException("The fixture is not initialized.");

    public string VirtualHost => Settings["Pnmt:Messaging:VirtualHost"]!;

    public PlatformContainersFixture Containers => containers;

    public IServiceProvider Services => Api.Services;

    /// <summary>Messages en attente dans une file du virtual host de la classe.</summary>
    public async Task<int> QueueDepthAsync(string queue)
    {
        var output = await Containers.RabbitMqCtlAsync("list_queues", "-p", VirtualHost, "--no-table-headers", "name", "messages");
        var line = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Single(line => line.StartsWith(queue + "\t", StringComparison.Ordinal));
        return int.Parse(line.Split('\t')[1], System.Globalization.CultureInfo.InvariantCulture);
    }

    private WebApplicationFactory<Program> Api => _api ?? throw new InvalidOperationException("The API is not started.");

    /// <summary>Client de l'API ; anonyme si <paramref name="token"/> est absent.</summary>
    public HttpClient CreateClient(string? token = null)
    {
        var client = Api.CreateClient();
        if (token is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return client;
    }

    /// <summary>Démarre un worker sur la même base et le même virtual host ; arrêté avec la fixture.</summary>
    public IServiceProvider StartWorker(string profile)
    {
        var worker = new WebApplicationFactory<workers::Program>().WithWebHostBuilder(builder =>
        {
            Apply(builder);
            builder.UseSetting(WorkerProfiles.EnvironmentVariable, profile);
            builder.ConfigureTestServices(services => ConfigureServices(services, profile));
        });
        _hosts.Add(worker);
        return worker.Services;
    }

    public virtual async ValueTask InitializeAsync()
    {
        _settings = await CreateSettingsAsync();
        await MigrateAsync();
        _api = StartApi();
    }

    /// <summary>Démarre une instance de l'API sur la même base ; arrêtée avec la fixture.</summary>
    /// <param name="overrides">Configuration propre à cette instance.</param>
    public WebApplicationFactory<Program> StartApi(IReadOnlyDictionary<string, string?>? overrides = null)
    {
        var api = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            Apply(builder);
            builder.UseSetting("Pnmt:Cors:Origins:0", AllowedOrigin);
            foreach (var (key, value) in overrides ?? new Dictionary<string, string?>(StringComparer.Ordinal))
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureTestServices(services =>
            {
                Tokens.Trust(services);
                ConfigureServices(services, "api");
            });
        });
        _hosts.Add(api);
        _ = api.Services; // démarrage immédiat : schéma wolverine et files sont créés ici
        return api;
    }

    public virtual async ValueTask DisposeAsync()
    {
        foreach (var host in Enumerable.Reverse(_hosts))
        {
            await host.DisposeAsync();
        }

        Tokens.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>Configuration des hôtes ; une classe dérivée peut ajouter des dépendances.</summary>
    protected virtual Task<IReadOnlyDictionary<string, string?>> CreateSettingsAsync() =>
        containers.CreateIsolatedSettingsAsync();

    /// <summary>Applique les migrations des modules ; une classe dérivée peut compléter.</summary>
    protected virtual async Task MigrateAsync()
    {
        var (exitCode, output) = await ApiProcess.MigrateAsync(
            Settings["ConnectionStrings:Pnmt"]!, TestContext.Current.CancellationToken);
        if (exitCode != 0)
        {
            throw new InvalidOperationException($"Pnmt.Api --migrate exited with code {exitCode}: {output}");
        }
    }

    /// <param name="host"><c>api</c>, ou le profil du worker.</param>
    protected virtual void ConfigureServices(IServiceCollection services, string host)
    {
    }

    private void Apply(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Test");
        foreach (var (key, value) in Settings)
        {
            builder.UseSetting(key, value);
        }
    }
}
