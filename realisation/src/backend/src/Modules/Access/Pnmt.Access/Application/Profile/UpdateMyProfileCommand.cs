using System.Text.Json;
using FluentValidation;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Domain;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Profile;

/// <summary>Une valeur absente ne change rien.</summary>
[Audited("access.update-my-profile")]
public sealed record UpdateMyProfileCommand(string? DisplayName, bool? Email, bool? InApp)
{
    public override string ToString() => nameof(UpdateMyProfileCommand);
}
