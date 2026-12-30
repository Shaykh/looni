using Pnmt.SharedKernel.Messaging;

namespace Pnmt.Organization.Contracts.IntegrationEvents;

/// <summary>Une unité est créée (catalogue des événements §4.1).</summary>
[IntegrationEvent("organization.unit-created.v1", DataClassification.Internal)]
public sealed record OrganizationUnitCreatedV1(Guid UnitId, Guid? ParentId, Guid InstitutionId, string Type, string Name);
