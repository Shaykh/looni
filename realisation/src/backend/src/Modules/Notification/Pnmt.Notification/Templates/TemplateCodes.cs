namespace Pnmt.Notification.Templates;

/// <summary>Gabarits de la matrice RG-250 servis par l'itération 01.</summary>
public static class TemplateCodes
{
    public const string RoleChanged = "access.role-changed";
    public const string AffiliationRequested = "access.affiliation-requested";
    public const string AffiliationDecided = "access.affiliation-decided";
    public const string AffiliationExpiring = "access.affiliation-expiring";

    public const string ProviderAccountExpiring = "access.provider-account-expiring";

    /// <summary>Non désactivable (RG-252 et matrice RG-250).</summary>
    public static bool IsMandatory(string templateCode) =>
        !string.Equals(templateCode, AffiliationRequested, StringComparison.Ordinal);
}
