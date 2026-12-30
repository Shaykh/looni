using Pnmt.SharedKernel.Messaging;

namespace Pnmt.Access.Contracts.IntegrationEvents;

/// <summary>Une affectation de rôle a été révoquée.</summary>
/// <param name="Reason"><c>manual</c>, <c>expired</c>, <c>periodic_review</c> ou <c>account_disabled</c>.</param>
/// <param name="EndDate">Dernier jour de l'affectation, présent si la raison est <c>expired</c>.</param>
[IntegrationEvent("access.role-revoked.v1", DataClassification.Internal)]
public sealed record RoleRevokedV1(Guid AssignmentId, Guid UserId, string Role, string Reason, DateOnly? EndDate = null);
