using Pnmt.Organization.Domain.Units;

namespace Pnmt.Organization.Application.Units;

/// <param name="ParentId">Enfants directs de cette unité.</param>
/// <param name="RootsOnly">Établissements seulement ; exclut <c>ParentId</c>.</param>
/// <param name="Type">Type d'unité.</param>
/// <param name="IncludeInactive">Unités désactivées comprises.</param>
/// <param name="Search">Fragment du nom ou du sigle, sans tenir compte de la casse.</param>
public sealed record UnitFilter(Guid? ParentId, bool RootsOnly, UnitType? Type, bool IncludeInactive, string? Search = null);
