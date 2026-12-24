using System.Security.Cryptography;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace Pnmt.IntegrationTests.Fixtures;

/// <summary>
/// Ajoute le stockage S3 de développement : RustFS (ADR-002, DAT §9.1). L'image peut être remplacée par
/// <c>PNMT_TEST_S3_IMAGE</c> (facultative) ; elle doit exposer l'API S3 en HTTP sur le port 9000 et lire
/// ses identifiants dans <c>RUSTFS_ACCESS_KEY</c> et <c>RUSTFS_SECRET_KEY</c>. Les identifiants sont générés
/// à chaque exécution, injectés dans le conteneur et transmis à l'API.
/// </summary>
public sealed class PlatformContainersFixture : MessagingContainersFixture
{
    private const string ImageVariable = "PNMT_TEST_S3_IMAGE";
    private const string DefaultImage = "rustfs/rustfs:1.1.0";
    private const int S3Port = 9000;

    private readonly string _accessKey = RandomNumberGenerator.GetHexString(20);
    private readonly string _secretKey = RandomNumberGenerator.GetHexString(40);

    private IContainer? _s3;

    public override IReadOnlyDictionary<string, string?> GetSettings()
    {
        var s3 = _s3 ?? throw new InvalidOperationException("The S3 container is not started.");

        return new Dictionary<string, string?>(base.GetSettings(), StringComparer.Ordinal)
        {
            ["Pnmt:Storage:Endpoint"] = $"http://{s3.Hostname}:{s3.GetMappedPublicPort(S3Port)}",
            ["Pnmt:Storage:AccessKey"] = _accessKey,
            ["Pnmt:Storage:SecretKey"] = _secretKey,
        };
    }

    public override async ValueTask InitializeAsync()
    {
        var image = Environment.GetEnvironmentVariable(ImageVariable);

        await base.InitializeAsync();

        // Prêt dès qu'une réponse HTTP arrive, quel qu'en soit le statut : une requête non signée est refusée.
        _s3 = new ContainerBuilder(string.IsNullOrWhiteSpace(image) ? DefaultImage : image)
            .WithEnvironment("RUSTFS_ACCESS_KEY", _accessKey)
            .WithEnvironment("RUSTFS_SECRET_KEY", _secretKey)
            .WithPortBinding(S3Port, assignRandomHostPort: true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(
                request => request.ForPort(S3Port).ForPath("/").ForStatusCodeMatching(_ => true)))
            .Build();
        await _s3.StartAsync();
    }

    public override async ValueTask DisposeAsync()
    {
        if (_s3 is not null)
        {
            await _s3.DisposeAsync();
        }

        await base.DisposeAsync();
    }
}
