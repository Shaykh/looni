using FluentValidation;
using Pnmt.Access.Application.Identity;
using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Access.Domain;
using Pnmt.Access.Domain.Roles;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Identity;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Users;

public static class BootstrapNationalAdminHandler
{
    private const string DisplayName = "Administrateur national";

    public static async Task<Result<CreatedAccount>> Handle(
        BootstrapNationalAdminCommand command,
        IUserAccounts accounts,
        IIdentityProvider identity,
        IIntegrationEventPublisher events,
        IIdentitySync sync,
        IAuditContext audit,
        TimeProvider clock,
        CancellationToken ct)
    {
        // Deux lancements simultanés passent l'un après l'autre : le second voit le compte du premier.
        await accounts.LockNationalAdminsAsync(ct).ConfigureAwait(false);
        if (await accounts.AnyNationalAdminAsync(ct).ConfigureAwait(false))
        {
            return AccessErrors.RoleAlreadyAssigned;
        }

        var email = command.Email.Trim();
        if (await accounts.EmailExistsAsync(email, ct).ConfigureAwait(false))
        {
            return AccessErrors.DuplicateEmail;
        }

        var created = await command.Provisioning
            .CreateAsync(identity, new NewIdentity(email, DisplayName), ct).ConfigureAwait(false);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var now = clock.GetUtcNow();
        var profile = UserProfile.Create(created.Value, email, DisplayName, now);
        accounts.Add(profile);
        accounts.RequireActivation(profile.Id);
        var assignment = RoleAssignment.Grant(
            profile.Id, Role.NationalAdmin, scopeUnitId: null, grantedBy: null, endDate: null, now);
        accounts.Add(assignment);
        accounts.Add(RoleAssignment.Grant(profile.Id, Role.Reader, scopeUnitId: null, grantedBy: null, endDate: null, now));

        audit.SetResource("user", profile.Id);
        audit.SetAfter(new { roles = new[] { Role.NationalAdmin, Role.Reader } });
        await events.PublishAsync(
            new RoleAssignedV1(assignment.Id, profile.Id, assignment.Role, ScopeUnitId: null, EndDate: null), ct: ct)
            .ConfigureAwait(false);
        await sync.RequestAsync(profile.Id).ConfigureAwait(false);

        return new CreatedAccount(profile.Id, profile.ExternalId);
    }
}
