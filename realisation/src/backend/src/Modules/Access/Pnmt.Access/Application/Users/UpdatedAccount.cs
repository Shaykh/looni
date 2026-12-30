using FluentValidation;
using Pnmt.Access.Application.Identity;
using Pnmt.Access.Application.Roles;
using Pnmt.Access.Domain;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Users;

/// <param name="ExternalId"><c>sub</c> du compte, pour l'invalidation de ses droits.</param>
public sealed record UpdatedAccount(string ExternalId);
