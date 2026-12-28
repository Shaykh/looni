namespace Pnmt.Notification.Templates;

/// <summary>Noms des variables d'une commande d'envoi : identifiants, codes et dates seulement.</summary>
public static class TemplateVariables
{
    public const string Change = "change";
    public const string Role = "role";
    public const string ScopeUnitId = "scopeUnitId";
    public const string EndDate = "endDate";
    public const string RevocationReason = "revocationReason";
    public const string RequestId = "requestId";
    public const string InstitutionId = "institutionId";
    public const string AffiliationStatus = "affiliationStatus";
    public const string Decision = "decision";

    public const string Assigned = "assigned";
    public const string Revoked = "revoked";
    public const string Rejected = "rejected";
    public const string Approved = "approved";

    public const string DateFormat = "yyyy-MM-dd";
}
