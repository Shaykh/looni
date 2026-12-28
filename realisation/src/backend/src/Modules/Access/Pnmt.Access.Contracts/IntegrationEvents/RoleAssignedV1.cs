using Pnmt.SharedKernel.Messaging;

namespace Pnmt.Access.Contracts.IntegrationEvents;

/// <summary>Une affectation de rôle a été créée.</summary>
[IntegrationEvent("access.role-assigned.v1", DataClassification.Internal)]
public sealed record RoleAssignedV1(Guid AssignmentId, Guid UserId, string Role, Guid? ScopeUnitId, DateOnly? EndDate);
