using FluentValidation;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Domain;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Roles;

[Audited("access.confirm-role-assignments")]
public sealed record ConfirmRoleAssignmentsCommand(IReadOnlyList<Guid> AssignmentIds);
