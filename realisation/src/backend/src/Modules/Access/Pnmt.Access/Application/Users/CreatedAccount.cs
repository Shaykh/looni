using Pnmt.Infrastructure.Common.Identity;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Users;

/// <param name="UserId">Profil créé.</param>
/// <param name="ExternalId"><c>sub</c> du compte.</param>
public sealed record CreatedAccount(Guid UserId, string ExternalId);
