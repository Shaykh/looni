using Pnmt.SharedKernel;

namespace Pnmt.Infrastructure.Common.Storage;

/// <summary>Stockage objet, limité à l'API S3 standard (ADR-002).</summary>
public interface IObjectStorage
{
    /// <summary>
    /// Écrit l'objet et renvoie son SHA-256 (hexadécimal minuscule). Si <paramref name="expectedSha256"/>
    /// diffère, rien n'est écrit et l'échec porte le code <c>file.checksum-mismatch</c>.
    /// </summary>
    Task<Result<string>> PutAsync(string bucket, string key, Stream content, string? expectedSha256, CancellationToken ct);

    Task<Stream> OpenReadAsync(string bucket, string key, CancellationToken ct);

    Task<bool> ExistsAsync(string bucket, string key, CancellationToken ct);

    Task<Uri> GetPresignedGetUrlAsync(string bucket, string key, TimeSpan ttl);

    Task DeleteAsync(string bucket, string key, CancellationToken ct);
}
