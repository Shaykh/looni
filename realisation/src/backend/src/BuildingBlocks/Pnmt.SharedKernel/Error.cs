namespace Pnmt.SharedKernel;

/// <summary>Erreur métier prévue, identifiée par un code stable du catalogue (Guide A7).</summary>
public sealed record Error(
    string Code,
    string Message,
    ErrorCategory Category,
    IReadOnlyDictionary<string, string[]>? Details = null);
