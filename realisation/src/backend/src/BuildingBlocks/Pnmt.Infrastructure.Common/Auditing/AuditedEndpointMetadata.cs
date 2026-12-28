namespace Pnmt.Infrastructure.Common.Auditing;

/// <summary>Posé par <see cref="AuditedEndpointExtensions.Audits{TCommand}"/> sur un endpoint d'écriture.</summary>
/// <param name="Action">Action de la commande auditée.</param>
/// <param name="ResourceType">Type de la ressource désignée par la route ; absent si la route n'en désigne pas.</param>
/// <param name="RouteKey">Paramètre de route qui porte son identifiant.</param>
public sealed record AuditedEndpointMetadata(string Action, string? ResourceType, string? RouteKey);
