namespace Pnmt.Notification.Templates;

/// <summary>Section <c>Pnmt:Notification</c> : adresses publiques des deux interfaces.</summary>
public sealed class NotificationLinkOptions
{
    public const string SectionName = "Pnmt:Notification";

    /// <summary>« Mon compte » du portail.</summary>
    public const string MyAccountPath = "mon-compte";

    /// <summary>Demandes d'affiliation du back-office.</summary>
    public const string AffiliationRequestsPath = "demandes-affiliation";

    public string PortalBaseUrl { get; set; } = string.Empty;

    public string BackofficeBaseUrl { get; set; } = string.Empty;

    public string MyAccount => Combine(PortalBaseUrl, MyAccountPath);

    public string AffiliationRequests => Combine(BackofficeBaseUrl, AffiliationRequestsPath);

    private static string Combine(string baseUrl, string path) => $"{baseUrl.TrimEnd('/')}/{path}";
}
