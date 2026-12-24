using System.Buffers;
using System.Net;
using System.Security.Cryptography;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Transfer;
using Microsoft.Extensions.Options;
using Pnmt.SharedKernel;

namespace Pnmt.Infrastructure.Common.Storage;

public sealed class S3ObjectStorage(IAmazonS3 client, IOptions<StorageOptions> options, TimeProvider clock) : IObjectStorage
{
    private const int BufferSize = 81920;

    public async Task<Result<string>> PutAsync(string bucket, string key, Stream content, string? expectedSha256, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(content);

        // L'empreinte est vérifiée AVANT l'écriture : un objet verrouillé (WORM) ne pourrait pas être supprimé ensuite.
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        var buffered = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, BufferSize, FileOptions.Asynchronous | FileOptions.DeleteOnClose);
        await using (buffered.ConfigureAwait(false))
        {
            var sha256 = await CopyAndHashAsync(content, buffered, ct).ConfigureAwait(false);
            if (expectedSha256 is not null && !string.Equals(sha256, expectedSha256, StringComparison.OrdinalIgnoreCase))
            {
                return new Error(ErrorCodes.FileChecksumMismatch, "L'empreinte déclarée est différente.", ErrorCategory.Validation);
            }

            buffered.Position = 0;
            using var transfer = new TransferUtility(client);
            await transfer.UploadAsync(
                new TransferUtilityUploadRequest
                {
                    BucketName = bucket,
                    Key = key,
                    InputStream = buffered,
                    AutoCloseStream = false,
                },
                ct).ConfigureAwait(false);

            return sha256;
        }
    }

    public async Task<Stream> OpenReadAsync(string bucket, string key, CancellationToken ct)
    {
        var response = await client.GetObjectAsync(bucket, key, ct).ConfigureAwait(false);
        return response.ResponseStream;
    }

    public async Task<bool> ExistsAsync(string bucket, string key, CancellationToken ct)
    {
        try
        {
            await client.GetObjectMetadataAsync(bucket, key, ct).ConfigureAwait(false);
            return true;
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    public async Task<Uri> GetPresignedGetUrlAsync(string bucket, string key, TimeSpan ttl)
    {
        var url = await client.GetPreSignedURLAsync(new GetPreSignedUrlRequest
        {
            BucketName = bucket,
            Key = key,
            Verb = HttpVerb.GET,
            Expires = clock.GetUtcNow().Add(ttl).UtcDateTime,
            Protocol = options.Value.Endpoint.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ? Protocol.HTTP : Protocol.HTTPS,
        }).ConfigureAwait(false);

        return new Uri(url);
    }

    public Task DeleteAsync(string bucket, string key, CancellationToken ct) => client.DeleteObjectAsync(bucket, key, ct);

    private static async Task<string> CopyAndHashAsync(Stream source, Stream destination, CancellationToken ct)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
        try
        {
            int read;
            while ((read = await source.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
            {
                hash.AppendData(buffer, 0, read);
                await destination.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
}
