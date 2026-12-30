namespace Pnmt.Organization.Domain.Settings;

/// <summary>Diffusion par défaut d'un établissement. Sans embargo (H7).</summary>
public sealed record DefaultAccessPolicy(
    AccessLevel ViewLevel, AccessLevel DownloadLevel, RecordVisibility RecordVisibility, string? LicenseCode = null);
