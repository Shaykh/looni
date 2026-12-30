using Pnmt.Access.Application.Identity;
using Pnmt.Access.Application.Roles;
using Pnmt.Access.Domain;
using Pnmt.Access.Domain.Roles;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Users;

public static class UpdateUserHandler
{
    public static async Task<Result<UpdatedAccount>> Handle(
        UpdateUserCommand command,
        IUserAccounts accounts,
        IUserDirectory directory,
        ICurrentUser user,
        IScopeGuard scope,
        IIdentitySync sync,
        IAuditContext audit,
        TimeProvider clock,
        CancellationToken ct)
    {
        audit.SetResource("user", command.UserId);

        // RG-018.
        if (user.UserId == command.UserId)
        {
            return AccessErrors.SelfChangeForbidden;
        }

        // RG-027 : le verrou précède toute lecture de l'état à compter.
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
        var assignments = await accounts.ActiveAssignmentsAsync(target.Id, today, ct).ConfigureAwait(false);
        var change = RequestedChange.Of(command, target);
        var national = ActorRights.IsNational(user);

        var allowed = await CheckAsync(command, target, assignments, change, accounts, user, scope, today, ct)
            .ConfigureAwait(false);
        if (allowed.IsFailure)
        {
            return allowed.Error;
        }

        // RG-023 : retirer la date d'un prestataire dont le rôle est terminé met fin à cette qualité.
        var endsProvider = change.RemovesEndDate
            && await accounts.IsProviderAsync(target.Id, ct).ConfigureAwait(false);

        Apply(command, target, change, national, endsProvider, audit, now);

        if (change.StatusChanged || change.EndDateChanged)
        {
            await sync.RequestAsync(target.Id).ConfigureAwait(false);
        }

        return new UpdatedAccount(target.ExternalId);
    }

    private static async Task<Result> CheckAsync(
        UpdateUserCommand command,
        UserProfile target,
        IReadOnlyList<RoleAssignment> assignments,
        RequestedChange change,
        IUserAccounts accounts,
        ICurrentUser user,
        IScopeGuard scope,
        DateOnly today,
        CancellationToken ct)
    {
        // H2 : suspendre un compte qui porte un rôle de gestion hors portée est refusé.
        if (change.StatusChanged || change.EndDateChanged)
        {
            foreach (var assignment in assignments.Where(a => Role.RequiresSecondFactor(a.Role)))
            {
                if (!await ActorRights.CoversAsync(user, scope, assignment.ScopeUnitId, ct).ConfigureAwait(false))
                {
                    return ScopeErrors.OutOfScope;
                }
            }
        }

        if (!ActorRights.IsNational(user))
        {
            var reserved = await CheckNationalOnlyAsync(target, assignments, change, command.AccountEndDate, accounts, ct).ConfigureAwait(false);
            if (reserved.IsFailure)
            {
                return reserved;
            }
        }

        if (target.Version != command.ExpectedVersion)
        {
            return AccessErrors.Stale;
        }

        var endDate = CheckEndDate(command, assignments, change, today);
        if (endDate.IsFailure)
        {
            return endDate;
        }

        // RG-027 : suspension, désactivation, première date de fin ou date avancée. Un report ne retire rien.
        var endDateAdvanced = command.AccountEndDate is { } next
            && (target.AccountEndDate is not { } current || next < current);
        var restricted = (change.StatusChanged && change.Status != UserStatus.Active) || endDateAdvanced;
        if (restricted
            && target.IsUsableOn(today)
            // Un compte jamais connecté avec son second facteur n'est pas compté : le retirer ne réduit pas le nombre.
            && target.MfaLoginAt is not null
            && assignments.Any(a => string.Equals(a.Role, Role.NationalAdmin, StringComparison.Ordinal))
            && await accounts.CountPermanentNationalAdminsAsync(target.Id, ct).ConfigureAwait(false) < 2)
        {
            return AccessErrors.LastNationalAdmins;
        }

        // RG-023 : l'entreprise d'un prestataire ne peut pas être effacée.
        return command.ProviderCompany is { } company
            && string.IsNullOrWhiteSpace(company)
            && assignments.Any(a => string.Equals(a.Role, Role.DigitizationProvider, StringComparison.Ordinal))
                ? AccessErrors.Invalid("providerCompany", "Entreprise obligatoire pour un prestataire.")
                : Result.Success();
    }

    // Ce qu'un administrateur d'établissement ne peut pas faire sur un compte de sa portée (RG-018, RG-023).
    private static async Task<Result> CheckNationalOnlyAsync(
        UserProfile target,
        IReadOnlyList<RoleAssignment> assignments,
        RequestedChange change,
        DateOnly? requestedEndDate,
        IUserAccounts accounts,
        CancellationToken ct)
    {
        var institutionAdmin = assignments.Any(a => string.Equals(a.Role, Role.InstitutionAdmin, StringComparison.Ordinal));
        var nationalAdmin = assignments.Any(a => string.Equals(a.Role, Role.NationalAdmin, StringComparison.Ordinal));
        if ((institutionAdmin && (change.StatusChanged || change.EndDateChanged || change.Renamed))
            || (nationalAdmin && change.Renamed))
        {
            return AccessErrors.RoleNotAssignable;
        }

        // Prestataire : seule la suspension d'un compte actif reste ouverte.
        var suspension = target.Status == UserStatus.Active && change.Status == UserStatus.Suspended;
        if ((change.CompanyChanged || change.EndDateChanged || (change.StatusChanged && !suspension))
            && await accounts.IsProviderAsync(target.Id, ct).ConfigureAwait(false))
        {
            return AccessErrors.RoleNotAssignable;
        }

        // Ni réactivation, ni autre statut, tant que l'arrêt n'a pas été décidé par un administrateur d'établissement ;
        // une origine inconnue (système, donnée antérieure) compte comme nationale.
        if (change.StatusChanged && target.Status != UserStatus.Active && !target.StatusLiftableByInstitution)
        {
            return AccessErrors.AccessDenied;
        }

        // La date fixée par un national-admin est un plafond : ni retirée, ni dépassée.
        return change.RemovesEndDate || requestedEndDate > target.NationalEndDateCeiling
            ? AccessErrors.AccessDenied
            : Result.Success();
    }

    private static Result CheckEndDate(
        UpdateUserCommand command,
        IReadOnlyList<RoleAssignment> assignments,
        RequestedChange change,
        DateOnly today)
    {
        if (change.RemovesEndDate)
        {
            // RG-023 : la date d'un prestataire ne se retire pas tant que son rôle est en cours.
            return assignments.Any(a => string.Equals(a.Role, Role.DigitizationProvider, StringComparison.Ordinal))
                ? AccessErrors.Invalid("accountEndDate", "Date de fin de compte obligatoire pour un prestataire.")
                : Result.Success();
        }

        // RG-023, comme à la création : une date de fin nouvelle est à venir.
        return change.EndDateChanged && command.AccountEndDate <= today
            ? AccessErrors.Invalid("accountEndDate", "La date de fin de compte doit être à venir.")
            : Result.Success();
    }

    private static void Apply(
        UpdateUserCommand command,
        UserProfile target,
        RequestedChange change,
        bool national,
        bool endsProvider,
        IAuditContext audit,
        DateTimeOffset now)
    {
        audit.SetBefore(new
        {
            status = target.Status,
            target.StatusLiftableByInstitution,
            target.AccountEndDate,
            target.NationalEndDateCeiling,
            target.ProviderCompany,
            target.ProviderEndedOn,
        });
        if (endsProvider)
        {
            target.EndProviderStatus(DateOnly.FromDateTime(now.UtcDateTime));
        }

        if (change.Renamed)
        {
            target.Rename(command.DisplayName!);
        }

        if (command.ProviderCompany is not null)
        {
            target.SetProviderCompany(command.ProviderCompany);
        }

        if (change.EndDateChanged)
        {
            target.SetAccountEndDate(command.AccountEndDate);
        }

        // Une date posée, renvoyée ou retirée par un national-admin fixe ou efface le plafond.
        if (national && (command.AccountEndDate is not null || change.RemovesEndDate))
        {
            target.SetNationalEndDateCeiling(command.AccountEndDate);
        }

        // Un national-admin qui confirme un arrêt le reprend à son compte.
        if (change.StatusChanged || (national && command.Status is not null))
        {
            target.ChangeStatus(change.Status, liftableByInstitution: !national && change.Status != UserStatus.Active);
        }

        target.Touch(now);
        audit.SetAfter(new
        {
            status = target.Status,
            target.StatusLiftableByInstitution,
            target.AccountEndDate,
            target.NationalEndDateCeiling,
            target.ProviderCompany,
            target.ProviderEndedOn,
            displayNameChanged = change.Renamed,
        });
    }

    /// <summary>Ce que la requête change réellement ; une valeur identique n'est pas un changement.</summary>
    private sealed record RequestedChange(
        UserStatus Status,
        bool StatusChanged,
        bool EndDateChanged,
        bool RemovesEndDate,
        bool CompanyChanged,
        bool Renamed)
    {
        public static RequestedChange Of(UpdateUserCommand command, UserProfile target)
        {
            var status = command.Status is { } code ? Enum.Parse<UserStatus>(code, ignoreCase: true) : target.Status;
            var removes = command.RemovesAccountEndDate && target.AccountEndDate is not null;
            var company = string.IsNullOrWhiteSpace(command.ProviderCompany) ? null : command.ProviderCompany.Trim();
            return new RequestedChange(
                status,
                status != target.Status,
                removes || (command.AccountEndDate is not null && command.AccountEndDate != target.AccountEndDate),
                removes,
                command.ProviderCompany is not null
                    && !string.Equals(company, target.ProviderCompany, StringComparison.Ordinal),
                command.DisplayName is { } name
                    && !string.Equals(name.Trim(), target.DisplayName, StringComparison.Ordinal));
        }
    }
}
