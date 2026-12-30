namespace Pnmt.Organization.Domain.Settings;

/// <summary>Niveau du circuit de validation (RG-006).</summary>
/// <param name="Order">Rang à partir de 1.</param>
/// <param name="Kind">Nature du niveau.</param>
/// <param name="UnitId">Unité de l'établissement dont les validateurs traitent ce niveau.</param>
public sealed record ValidationLevel(int Order, ValidationLevelKind Kind, Guid? UnitId = null);
