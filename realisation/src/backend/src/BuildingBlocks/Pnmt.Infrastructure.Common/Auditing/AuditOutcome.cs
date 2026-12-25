namespace Pnmt.Infrastructure.Common.Auditing;

/// <summary>Valeurs de <c>audit_entry.outcome</c> (Sécurité §10).</summary>
public static class AuditOutcome
{
    public const string Success = "success";

    /// <summary>Refus d'autorisation.</summary>
    public const string Denied = "denied";

    /// <summary>Toute autre cause d'échec, erreur technique comprise.</summary>
    public const string Failed = "failed";
}
