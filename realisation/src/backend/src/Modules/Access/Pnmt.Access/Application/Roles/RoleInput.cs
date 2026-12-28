using FluentValidation;

namespace Pnmt.Access.Application.Roles;

/// <summary><c>RoleAssignmentInput</c> du contrat.</summary>
public sealed record RoleInput(string Role, Guid? ScopeUnitId = null, DateOnly? EndDate = null);
