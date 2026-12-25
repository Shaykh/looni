namespace Pnmt.Organization.Domain.Units;

/// <summary>Résultat d'une modification acceptée.</summary>
/// <param name="Unit">Unité modifiée.</param>
/// <param name="Changes">
/// Valeurs de <see cref="UnitChangeKinds"/> ; vide si seuls la ville ou le site ont changé, ou rien.
/// </param>
/// <param name="PreviousParentId">Ancien parent, renseigné pour un déplacement seulement.</param>
/// <param name="NewParentId">Nouveau parent, renseigné pour un déplacement seulement.</param>
public sealed record UnitChangeSet(
    OrganizationUnit Unit, IReadOnlyList<string> Changes, Guid? PreviousParentId, Guid? NewParentId)
{
    public bool IsMove => NewParentId is not null;
}
