namespace Pnmt.Infrastructure.Common.Storage;

/// <summary>Section <c>Pnmt:Storage</c>. Les clés d'accès sont des secrets (variables d'environnement ou user-secrets).</summary>
public sealed class StorageOptions
{
    public const string SectionName = "Pnmt:Storage";

    public string Endpoint { get; set; } = string.Empty;

    public string Region { get; set; } = "us-east-1";

    public string AccessKey { get; set; } = string.Empty;

    public string SecretKey { get; set; } = string.Empty;

    public bool ForcePathStyle { get; set; } = true;
}
