using Pnmt.Infrastructure.Common.Auditing;

namespace Pnmt.Access.Application.Affiliations;

/// <summary>Nouvelle authentification : date de connexion (RG-027) et affiliation automatique (RG-035).</summary>
/// <param name="UserId">Profil.</param>
/// <param name="Email">Courriel vérifié du jeton ; absent : la connexion est datée, sans affiliation.</param>
/// <param name="AuthenticatedAt">Claim <c>auth_time</c>.</param>
/// <param name="Audit">Entrée d'audit préparée, publiée seulement si une affiliation change.</param>
public sealed record ApplyAutomaticAffiliationCommand(
    Guid UserId, string? Email, DateTimeOffset AuthenticatedAt, RecordAuditEntry Audit)
{
    public override string ToString() => nameof(ApplyAutomaticAffiliationCommand);
}
