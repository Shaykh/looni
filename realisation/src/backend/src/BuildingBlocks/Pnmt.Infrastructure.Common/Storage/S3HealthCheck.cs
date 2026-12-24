using Amazon.S3;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Pnmt.Infrastructure.Common.Storage;

public sealed class S3HealthCheck(IAmazonS3 client) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        try
        {
            await client.ListBucketsAsync(cancellationToken).ConfigureAwait(false);
            return HealthCheckResult.Healthy();
        }
        catch (Exception exception) when (exception is AmazonS3Exception or HttpRequestException)
        {
            return new HealthCheckResult(context.Registration.FailureStatus, "S3 unreachable.", exception);
        }
    }
}
