using Pnmt.Infrastructure.Common.Auditing;

namespace Pnmt.Access.Application.Jobs;

/// <summary>Révoque une affectation échue.</summary>
[Audited("access.expire-role-assignment")]
public sealed record RevokeExpiredAssignmentCommand(Guid AssignmentId);
