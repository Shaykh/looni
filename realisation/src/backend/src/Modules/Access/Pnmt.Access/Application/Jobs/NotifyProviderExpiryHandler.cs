using Pnmt.Access.Application.Users;
using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Jobs;

public static class NotifyProviderExpiryHandler
{
    public static async Task<Result<ExpiredAccount>> Handle(
        NotifyProviderExpiryCommand command,
        IUserAccounts accounts,
        IExpiryStore store,
        IIntegrationEventPublisher events,
        IAuditContext audit,
        TimeProvider clock,
        CancellationToken ct)
    {
        audit.SetResource("user", command.UserId);
        await accounts.LockNationalAdminsAsync(ct).ConfigureAwait(false);

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var user = await accounts.FindAsync(command.UserId, ct).ConfigureAwait(false);
        // Suspendu compris : la désactivation à la date de fin le vise aussi (RG-023).
        if (user is not { Status: not UserStatus.Disabled, AccountEndDate: { } end }
            || end <= today
            || end > today.AddDays(ExpiryRules.NoticeDays))
        {
            return new ExpiredAccount(null);
        }

        var provider = await store.FindProviderAssignmentAsync(user.Id, ct).ConfigureAwait(false);
        if (provider is null
            || await store.IsMarkedAsync(user.Id, AccountExpiryMark.ProviderNoticed, end, ct).ConfigureAwait(false))
        {
            return new ExpiredAccount(null);
        }

        store.Add(new AccountExpiryMark(user.Id, AccountExpiryMark.ProviderNoticed, end));
        audit.SetScope(provider.ScopeUnitId);
        audit.SetAfter(new { user.AccountEndDate });
        await events.PublishAsync(new ProviderAccountExpiringV1(user.Id, end), provider.ScopeUnitId, ct)
            .ConfigureAwait(false);

        // Aucun droit ne change : rien à invalider.
        return new ExpiredAccount(null);
    }
}
