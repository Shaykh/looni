using Pnmt.Access.Application.Identity;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Access.Domain;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Roles;

[Audited("access.revoke-role")]
public sealed record RevokeRoleCommand(Guid UserId, Guid AssignmentId);
