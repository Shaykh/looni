using FluentValidation;
using Pnmt.Access.Application.Identity;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Access.Domain;
using Pnmt.Access.Domain.Roles;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.Organization.Contracts;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Roles;

public static class AssignRoleHandler
{
    public static async Task<Result<AssignedRole>> Handle(
        AssignRoleCommand command,
        IUserAccounts accounts,
        IUserDirectory directory,
        ICurrentUser user,
        IScopeGuard scope,
        IOrganizationModule organization,
        IIntegrationEventPublisher events,
        IIdentitySync sync,
        IAuditContext audit,
        TimeProvider clock,
        CancellationToken ct)
    {
        audit.SetResource("user", command.UserId);
        audit.SetScope(command.ScopeUnitId);

        // RG-018 : avant tout autre contrôle.
        if (user.UserId == command.UserId)
        {
            return AccessErrors.SelfChangeForbidden;
        }

        // Verrou de updateUser et revokeRole, avant toute lecture du compte : ni la date de fin ni l'entreprise d'un
        // prestataire ne disparaissent pendant l'attribution (RG-023).
        await accounts.LockNationalAdminsAsync(ct).ConfigureAwait(false);

        var target = await directory.IsVisibleAsync(command.UserId, ct).ConfigureAwait(false)
            ? await accounts.FindAsync(command.UserId, ct).ConfigureAwait(false)
            : null;
        if (target is null)
        {
            return AccessErrors.UserNotFound;
        }

        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var input = new RoleInput(command.Role, command.ScopeUnitId, command.EndDate);
        var allowed = await ActorRights
            .CheckGrantAsync(user, scope, organization, input, today, string.Empty, ct).ConfigureAwait(false);
        if (allowed.IsFailure)
        {
            return allowed.Error;
        }

        var provider = CheckProvider(command.Role, target, today);
        if (provider.IsFailure)
        {
            return provider.Error;
        }

        if (await accounts.IsAssignedAsync(target.Id, command.Role, command.ScopeUnitId, ct).ConfigureAwait(false))
        {
            return AccessErrors.RoleAlreadyAssigned;
        }

        var assignment = RoleAssignment.Grant(
            target.Id, command.Role, command.ScopeUnitId, user.UserId, command.EndDate, now);
        accounts.Add(assignment);

        audit.SetResource("role-assignment", assignment.Id);
        audit.SetAfter(new { userId = target.Id, assignment.Role, assignment.ScopeUnitId, assignment.EndDate });
        await events.PublishAsync(
            new RoleAssignedV1(assignment.Id, target.Id, assignment.Role, assignment.ScopeUnitId, assignment.EndDate),
            assignment.ScopeUnitId,
            ct).ConfigureAwait(false);
        await sync.RequestAsync(target.Id).ConfigureAwait(false);

        return new AssignedRole(target.ExternalId, await DescribeAsync(assignment, organization, ct).ConfigureAwait(false));
    }

    // RG-023.
    private static Result CheckProvider(string role, UserProfile target, DateOnly today)
    {
        if (!string.Equals(role, Role.DigitizationProvider, StringComparison.Ordinal))
        {
            return Result.Success();
        }

        if (target.ProviderCompany is null)
        {
            return AccessErrors.Invalid("providerCompany", "Entreprise obligatoire pour un prestataire.");
        }

        return target.AccountEndDate is { } end && end > today
            ? Result.Success()
            : AccessErrors.Invalid("accountEndDate", "Date de fin de compte à venir obligatoire.");
    }

    private static async Task<RoleAssignmentDto> DescribeAsync(
        RoleAssignment assignment, IOrganizationModule organization, CancellationToken ct)
    {
        string? unitName = null;
        if (assignment.ScopeUnitId is { } unitId)
        {
            var names = await organization.GetUnitNamesAsync([unitId], ct).ConfigureAwait(false);
            unitName = names.GetValueOrDefault(unitId);
        }

        return new RoleAssignmentDto(
            assignment.Id,
            assignment.Role,
            assignment.ScopeUnitId,
            assignment.EndDate,
            unitName,
            assignment.GrantedAt,
            assignment.ConfirmedAt);
    }
}
