extern alias workers;

using System.Net.Http.Headers;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Pnmt.IntegrationTests.Fixtures.Contract;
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

    /// <summary>Clé des numéros d'étudiant de la classe, tirée à chaque exécution.</summary>
    public string StudentNumberKey { get; } = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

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

    /// <summary>Worker <c>background</c> que le test arrête lui-même.</summary>
    public IDisposable StartDisposableWorker(IReadOnlyDictionary<string, string?> overrides)
    {
        StartWorker("background", overrides);
        var worker = _hosts[^1];
        _hosts.Remove(worker);
        return (IDisposable)worker;
    }

    /// <summary>Démarre un worker sur la même base et le même virtual host ; arrêté avec la fixture.</summary>
    /// <param name="overrides">Configuration propre à cette instance.</param>
    public IServiceProvider StartWorker(string profile, IReadOnlyDictionary<string, string?>? overrides = null)
    {
        var worker = new WebApplicationFactory<workers::Program>().WithWebHostBuilder(builder =>
        {
            Apply(builder);
            builder.UseSetting(WorkerProfiles.EnvironmentVariable, profile);
            UseIdentitySettings(builder);
            UseNotificationSettings(builder);
            foreach (var (key, value) in overrides ?? new Dictionary<string, string?>(StringComparer.Ordinal))
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureTestServices(services => ConfigureServices(services, profile));
        });
        _hosts.Add(worker);
        return worker.Services;
    }

    /// <summary>Arrête un worker démarré par <see cref="StartWorker"/>, sans attendre la fin de la classe.</summary>
    public async Task StopWorkerAsync(IServiceProvider services)
    {
        var worker = _hosts.OfType<WebApplicationFactory<workers::Program>>().Single(host => host.Services == services);
        _hosts.Remove(worker);
        await worker.DisposeAsync();
    }

    /// <summary>Arrête l'API de la classe, comme à l'arrêt d'une instance ; ses clients deviennent inutilisables.</summary>
    public async Task StopApiAsync()
    {
        var api = Api;
        _api = null;
        _hosts.Remove(api);
        await api.DisposeAsync();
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
            UseIdentitySettings(builder);
            builder.UseSetting("Pnmt:Cors:Origins:0", AllowedOrigin);
            foreach (var (key, value) in overrides ?? new Dictionary<string, string?>(StringComparer.Ordinal))
            {
                builder.UseSetting(key, value);
            }

            builder.ConfigureTestServices(services =>
            {
                // Toute réponse de l'API est comparée au schéma de son opération (REV-01-025).
                services.AddSingleton<IStartupFilter, ContractResponseFilter>();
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

    // Exigée de l'API et des workers au démarrage ; valeurs factices quand la classe n'en donne pas (aucun appel réel).
    private void UseIdentitySettings(IWebHostBuilder builder)
    {
        foreach (var (key, value) in new (string, string)[]
        {
            ("Pnmt:Identity:BaseUrl", "http://identity.test.invalid"),
            ("Pnmt:Identity:AdminClientId", "pnmt-api-admin"),
            ("Pnmt:Identity:AdminClientSecret", Guid.NewGuid().ToString("N")),
            ("Pnmt:Identity:ApiClientUuid", Guid.NewGuid().ToString()),
        })
        {
            if (!Settings.ContainsKey(key))
            {
                builder.UseSetting(key, value);
            }
        }
    }

    // Exigée des workers background ; valeurs factices quand la classe n'en donne pas (aucun courriel réel).
    private void UseNotificationSettings(IWebHostBuilder builder)
    {
        foreach (var (key, value) in new (string, string)[]
        {
            ("Pnmt:Smtp:Host", "smtp.test.invalid"),
            ("Pnmt:Smtp:Security", "None"),
            ("Pnmt:Smtp:From", "plateforme@pnmt.test.invalid"),
            ("Pnmt:Notification:PortalBaseUrl", "http://portail.test.invalid"),
            ("Pnmt:Notification:BackofficeBaseUrl", "http://backoffice.test.invalid"),
        })
        {
            if (!Settings.ContainsKey(key))
            {
                builder.UseSetting(key, value);
            }
        }
    }

    private void Apply(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Test");
        builder.UseSetting("Pnmt:StudentNumber:Keys:1", StudentNumberKey);
        foreach (var (key, value) in Settings)
        {
            builder.UseSetting(key, value);
        }
    }
}
