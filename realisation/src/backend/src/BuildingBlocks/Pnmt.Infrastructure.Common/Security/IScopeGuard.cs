using Pnmt.SharedKernel;

namespace Pnmt.Infrastructure.Common.Security;

/// <summary>Contrôle de portée d'un handler, avant toute modification (Sécurité §9).</summary>
public interface IScopeGuard
{
    /// <summary>
    /// Succès si <paramref name="unitId"/> est couverte par une portée d'un rôle utilisable admis par la politique
    /// de l'endpoint courant ; <c>access.out-of-scope</c> sinon, et hors requête HTTP.
    /// </summary>
    Task<Result> CheckAsync(Guid unitId, CancellationToken ct = default);
}
