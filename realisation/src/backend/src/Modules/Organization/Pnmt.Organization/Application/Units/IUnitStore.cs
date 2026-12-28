using Pnmt.Organization.Domain.Units;

namespace Pnmt.Organization.Application.Units;

/// <summary>Lecture des unités ; l'écriture passe par <see cref="IUnitTree"/> seul.</summary>
public interface IUnitStore
{
    /// <summary>
    /// Unité suivie par le contexte de la transaction ; <c>null</c> si elle n'existe pas. Avant une écriture, à
    /// appeler après <see cref="IUnitTree.LockAsync"/>.
    /// </summary>
    Task<OrganizationUnit?> FindAsync(Guid unitId, CancellationToken ct = default);

    /// <summary>Unités triées par nom puis identifiant.</summary>
    /// <param name="filter">Critères, cumulés.</param>
    /// <param name="ct">Annulation.</param>
    Task<IReadOnlyList<OrganizationUnit>> ListAsync(UnitFilter filter, CancellationToken ct = default);

    /// <summary>Historique, de la plus ancienne entrée à la plus récente.</summary>
    Task<IReadOnlyList<UnitHistoryEntry>> HistoryAsync(Guid unitId, CancellationToken ct = default);

    /// <summary>Identifiants de toutes les unités d'un établissement, lui-même compris.</summary>
    Task<IReadOnlySet<Guid>> InstitutionUnitIdsAsync(Guid institutionId, CancellationToken ct = default);
}
