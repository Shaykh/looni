namespace Pnmt.Organization.Contracts;

/// <summary>
/// Lecture du référentiel par les autres modules (DAT §5). Lit les données validées : les écritures non
/// encore validées de l'appelant ne sont pas visibles.
/// </summary>
public interface IOrganizationModule
{
    /// <summary>Unité, active ou non ; <c>null</c> si elle n'existe pas.</summary>
    Task<OrganizationUnitSummary?> GetUnitAsync(Guid unitId, CancellationToken ct = default);

    /// <summary>Noms par identifiant ; un identifiant inconnu est absent du résultat.</summary>
    Task<IReadOnlyDictionary<Guid, string>> GetUnitNamesAsync(IReadOnlyCollection<Guid> unitIds, CancellationToken ct = default);

    /// <summary>Établissement racine de chaque unité ; un identifiant inconnu est absent du résultat.</summary>
    Task<IReadOnlyDictionary<Guid, Guid>> GetInstitutionIdsAsync(IReadOnlyCollection<Guid> unitIds, CancellationToken ct = default);

    /// <summary>Vrai si <paramref name="ancestorId"/> est l'unité <paramref name="unitId"/> ou l'un de ses ancêtres.</summary>
    Task<bool> IsAncestorOrSelfAsync(Guid ancestorId, Guid unitId, CancellationToken ct = default);

    /// <summary>
    /// Établissement actif qui a déclaré ce domaine (correspondance exacte, sans tenir compte de la casse, avec ou
    /// sans <c>@</c> initial) ; <c>null</c> sinon.
    /// </summary>
    Task<Guid?> FindInstitutionByEmailDomainAsync(string domain, CancellationToken ct = default);

    /// <summary>Vrai si l'identifiant désigne un établissement (racine) actif.</summary>
    Task<bool> IsActiveInstitutionAsync(Guid institutionId, CancellationToken ct = default);
}
