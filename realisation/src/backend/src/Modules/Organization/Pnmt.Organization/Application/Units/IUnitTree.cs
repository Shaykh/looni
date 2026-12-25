using Pnmt.Organization.Domain.Units;
using Pnmt.SharedKernel;

namespace Pnmt.Organization.Application.Units;

/// <summary>
/// Seule voie d'écriture de la structure de l'arbre : unités et table de fermeture, dans la transaction de
/// l'appelant (handler transactionnel), sous le verrou consultatif de l'arbre.
/// </summary>
/// <remarks>
/// Les méthodes enregistrent les changements du <c>DbContext</c> (<c>SaveChanges</c>) sans valider la
/// transaction : les appeler après tous les autres contrôles. En cas d'échec, rien n'est modifié.
/// </remarks>
public interface IUnitTree
{
    /// <summary>
    /// Prend le verrou de l'arbre jusqu'à la fin de la transaction (réentrant). À appeler avant de lire ce qui
    /// conditionne une écriture : unité chargée, portée contrôlée.
    /// </summary>
    Task LockAsync(CancellationToken ct = default);

    Task<Result<OrganizationUnit>> CreateInstitutionAsync(NewInstitution definition, CancellationToken ct = default);

    Task<Result<OrganizationUnit>> CreateChildAsync(Guid parentId, NewUnit definition, CancellationToken ct = default);

    /// <summary>Renommage, déplacement (sous-arbre entier), désactivation, réactivation.</summary>
    Task<Result<UnitChangeSet>> UpdateAsync(Guid unitId, UnitUpdate update, Guid? changedBy, CancellationToken ct = default);
}
