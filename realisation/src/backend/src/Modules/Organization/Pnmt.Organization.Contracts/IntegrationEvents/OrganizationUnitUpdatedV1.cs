using Pnmt.SharedKernel.Messaging;

namespace Pnmt.Organization.Contracts.IntegrationEvents;

/// <summary>Renommage, déplacement, activation ou désactivation (catalogue des événements §4.1).</summary>
/// <param name="UnitId">Unité.</param>
/// <param name="Changes"><c>name</c>, <c>parent</c>, <c>active</c>.</param>
/// <param name="PreviousParentId">Ancien parent, pour un déplacement.</param>
/// <param name="NewParentId">Nouveau parent, pour un déplacement.</param>
[IntegrationEvent("organization.unit-updated.v1", DataClassification.Internal)]
public sealed record OrganizationUnitUpdatedV1(
    Guid UnitId, IReadOnlyList<string> Changes, Guid? PreviousParentId, Guid? NewParentId);
