namespace Pnmt.Access.Infrastructure;

/// <param name="Role">Code du rôle.</param>
/// <param name="ScopeUnitId">Portée.</param>
/// <param name="EndDate">Dernier jour de validité.</param>
public sealed record SnapshotAssignment(string Role, Guid? ScopeUnitId, DateOnly? EndDate, Guid? InstitutionId = null);
