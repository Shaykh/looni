using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace Pnmt.IntegrationTests.Fixtures;

/// <summary>
/// Ajoute le stockage S3 de développement. L'image n'est pas encore choisie (ADR-002) : elle est lue dans
/// <c>PNMT_TEST_S3_IMAGE</c> et doit exposer l'API S3 en HTTP sur le port 9000. Les identifiants
/// (<c>PNMT_TEST_S3_ACCESS_KEY</c>, <c>PNMT_TEST_S3_SECRET_KEY</c>) sont obligatoires et transmis à l'API ;
/// leur injection dans le conteneur, propre à l'image, reste à câbler après l'essai ADR-002.
/// </summary>
public sealed class PlatformContainersFixture : MessagingContainersFixture
{
    private const string ImageVariable = "PNMT_TEST_S3_IMAGE";
    private const string AccessKeyVariable = "PNMT_TEST_S3_ACCESS_KEY";
    private const string SecretKeyVariable = "PNMT_TEST_S3_SECRET_KEY";
    private const int S3Port = 9000;

    private IContainer? _s3;

    public override IReadOnlyDictionary<string, string?> GetSettings()
    {
        var s3 = _s3 ?? throw new InvalidOperationException("The S3 container is not started.");

        return new Dictionary<string, string?>(base.GetSettings(), StringComparer.Ordinal)
        {
            ["Pnmt:Storage:Endpoint"] = $"http://{s3.Hostname}:{s3.GetMappedPublicPort(S3Port)}",
            ["Pnmt:Storage:AccessKey"] = GetRequired(AccessKeyVariable),
            ["Pnmt:Storage:SecretKey"] = GetRequired(SecretKeyVariable),
        };
    }

    public override async ValueTask InitializeAsync()
    {
        var image = GetRequired(ImageVariable);
        GetRequired(AccessKeyVariable);
        GetRequired(SecretKeyVariable);

        await base.InitializeAsync();

        _s3 = new ContainerBuilder(image)
            .WithPortBinding(S3Port, assignRandomHostPort: true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilInternalTcpPortIsAvailable(S3Port))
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

    private static string GetRequired(string variable)
    {
        var value = Environment.GetEnvironmentVariable(variable);
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"{variable} is not set: see ADR-002 (DAT section 9.1)")
            : value;
    }
}
