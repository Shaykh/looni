using Amazon.Runtime;
using Amazon.S3;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Pnmt.Infrastructure.Common.Storage;

public static class StorageSetup
{
    public static IServiceCollection AddPnmtStorage(this IServiceCollection services)
    {
        services.AddOptions<StorageOptions>()
            .BindConfiguration(StorageOptions.SectionName)
            .Validate(
                o => Uri.TryCreate(o.Endpoint, UriKind.Absolute, out _),
                "Pnmt:Storage:Endpoint must be an absolute URL.")
            .Validate(
                o => !string.IsNullOrWhiteSpace(o.AccessKey) && !string.IsNullOrWhiteSpace(o.SecretKey),
                "Pnmt:Storage:AccessKey and Pnmt:Storage:SecretKey are required (environment variables or user-secrets).")
            .ValidateOnStart();

        services.TryAddSingleton<IAmazonS3>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<StorageOptions>>().Value;
            return new AmazonS3Client(
                new BasicAWSCredentials(options.AccessKey, options.SecretKey),
                new AmazonS3Config
                {
                    ServiceURL = options.Endpoint,
                    AuthenticationRegion = options.Region,
                    ForcePathStyle = options.ForcePathStyle,
                });
        });
        services.TryAddSingleton<IObjectStorage, S3ObjectStorage>();
        return services;
    }
}
