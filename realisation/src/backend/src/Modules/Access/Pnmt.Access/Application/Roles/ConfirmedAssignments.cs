using FluentValidation;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Domain;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Roles;

/// <summary><c>confirmed</c> du contrat.</summary>
public sealed record ConfirmedAssignments(int Confirmed);
