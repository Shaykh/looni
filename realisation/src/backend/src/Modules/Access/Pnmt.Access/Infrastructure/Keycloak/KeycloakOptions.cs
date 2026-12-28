namespace Pnmt.Access.Infrastructure.Keycloak;

/// <summary>Section <c>Pnmt:Identity</c>. Le secret du client est hors dépôt.</summary>
public sealed class KeycloakOptions
{
    public const string SectionName = "Pnmt:Identity";

    public string BaseUrl { get; set; } = string.Empty;

    public string Realm { get; set; } = "pnmt";

    public string AdminClientId { get; set; } = "pnmt-api-admin";

    public string AdminClientSecret { get; set; } = string.Empty;

    /// <summary>Identifiant interne du client <c>pnmt-api</c> : le compte de service ne peut pas le rechercher.</summary>
    public string ApiClientUuid { get; set; } = string.Empty;

    public bool IsComplete =>
        !string.IsNullOrWhiteSpace(BaseUrl) && !string.IsNullOrWhiteSpace(Realm)
        && !string.IsNullOrWhiteSpace(AdminClientId) && !string.IsNullOrWhiteSpace(AdminClientSecret)
        && !string.IsNullOrWhiteSpace(ApiClientUuid);
}
