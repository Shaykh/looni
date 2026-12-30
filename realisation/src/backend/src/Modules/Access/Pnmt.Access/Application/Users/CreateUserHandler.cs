using FluentValidation;
using Pnmt.Access.Application.Identity;
using Pnmt.Access.Application.Roles;
using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Access.Domain;
using Pnmt.Access.Domain.Roles;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Identity;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.Organization.Contracts;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Users;

public static class CreateUserHandler
{
    public static async Task<Result<CreatedAccount>> Handle(
        CreateUserCommand command,
        IUserAccounts accounts,
        IIdentityProvider identity,
        ICurrentUser user,
        IScopeGuard scope,
        IOrganizationModule organization,
        IIntegrationEventPublisher events,
        IIdentitySync sync,
        IAuditContext audit,
        TimeProvider clock,
        CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var requested = command.RoleAssignments;
        audit.SetScope(requested.Select(input => input.ScopeUnitId).FirstOrDefault(id => id is not null));

        // Tous les contrôles précèdent la création du compte d'identité.
        var allowed = await CheckRolesAsync(command, user, scope, organization, today, ct).ConfigureAwait(false);
        if (allowed.IsFailure)
        {
            return allowed.Error;
        }

        var email = command.Email.Trim();
        if (await accounts.EmailExistsAsync(email, ct).ConfigureAwait(false))
        {
            return AccessErrors.DuplicateEmail;
        }

        var displayName = command.DisplayName.Trim();
        var created = await command.Provisioning
            .CreateAsync(identity, new NewIdentity(email, displayName), ct).ConfigureAwait(false);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var profile = UserProfile.Create(created.Value, email, displayName, now);
        profile.SetProviderCompany(command.ProviderCompany);
        profile.SetAccountEndDate(command.AccountEndDate);
        profile.SetNationalEndDateCeiling(ActorRights.IsNational(user) ? command.AccountEndDate : null);
        accounts.Add(profile);
        if (command.SendActivation)
        {
            accounts.RequireActivation(profile.Id);
        }

        audit.SetResource("user", profile.Id);

        await GrantAsync(command, profile.Id, accounts, events, user.UserId, now, ct).ConfigureAwait(false);
        audit.SetAfter(new
        {
            roles = requested.Select(input => new { input.Role, input.ScopeUnitId, input.EndDate }),
            profile.AccountEndDate,
            profile.NationalEndDateCeiling,
        });
        await sync.RequestAsync(profile.Id).ConfigureAwait(false);

        return new CreatedAccount(profile.Id, profile.ExternalId);
    }

    private static async Task<Result> CheckRolesAsync(
        CreateUserCommand command,
        ICurrentUser user,
        IScopeGuard scope,
        IOrganizationModule organization,
        DateOnly today,
        CancellationToken ct)
    {
        var requested = command.RoleAssignments;
        for (var index = 0; index < requested.Count; index++)
        {
            var allowed = await ActorRights.CheckGrantAsync(
                user, scope, organization, requested[index], today, $"roleAssignments[{index}].", ct)
                .ConfigureAwait(false);
            if (allowed.IsFailure)
            {
                return allowed;
            }
        }

        if (requested.DistinctBy(input => (input.Role, input.ScopeUnitId)).Count() != requested.Count)
        {
            return AccessErrors.Invalid("roleAssignments", "Un même rôle est demandé deux fois sur la même portée.");
        }

        return command.AccountEndDate <= today
            ? AccessErrors.Invalid("accountEndDate", "La date de fin de compte doit être à venir.")
            : Result.Success();
    }

    private static async Task GrantAsync(
        CreateUserCommand command,
        Guid userId,
        IUserAccounts accounts,
        IIntegrationEventPublisher events,
        Guid? grantedBy,
        DateTimeOffset now,
        CancellationToken ct)
    {
        foreach (var input in command.RoleAssignments)
        {
            var assignment = RoleAssignment.Grant(userId, input.Role, input.ScopeUnitId, grantedBy, input.EndDate, now);
            accounts.Add(assignment);
            await events.PublishAsync(
                new RoleAssignedV1(assignment.Id, userId, assignment.Role, assignment.ScopeUnitId, assignment.EndDate),
                assignment.ScopeUnitId,
                ct).ConfigureAwait(false);
        }

        // Tout compte est au moins lecteur (Sécurité §2) ; ce rôle par défaut n'est pas annoncé par un événement.
        if (!command.RoleAssignments.Any(input => string.Equals(input.Role, Role.Reader, StringComparison.Ordinal)))
        {
            accounts.Add(RoleAssignment.Grant(userId, Role.Reader, scopeUnitId: null, grantedBy, endDate: null, now));
        }
    }
}
