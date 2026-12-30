using System.Text.Json;
using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Access.Domain.Affiliations;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Organization.Contracts;
using Pnmt.SharedKernel;
using Wolverine;

namespace Pnmt.Access.Application.Affiliations;

public static class ApplyAutomaticAffiliationHandler
{
    public static async Task<Result> Handle(
        ApplyAutomaticAffiliationCommand command,
        IAffiliationStore store,
        IOrganizationModule organization,
        IIntegrationEventPublisher events,
        IMessageBus bus,
        TimeProvider clock,
        CancellationToken ct)
    {
        // Avant toute lecture ou écriture : une connexion attend l'administrateur, elle n'échoue pas.
        await store.LockAccountAffiliationsAsync(command.UserId, ct).ConfigureAwait(false);
        if (!await store.ClaimAuthenticationAsync(command.UserId, command.AuthenticatedAt, ct).ConfigureAwait(false))
        {
            return Result.Success();
        }

        // Abidjan est en UTC : la date du jour est la date UTC.
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var user = await store.FindUserAsync(command.UserId, ct).ConfigureAwait(false);
        var at = command.Email?.LastIndexOf('@') ?? -1;
        if (user is null || !user.IsUsableOn(today) || at < 0
            || await organization.FindInstitutionByEmailDomainAsync(command.Email![(at + 1)..], ct).ConfigureAwait(false)
                is not { } institutionId)
        {
            return Result.Success();
        }

        var existing = await store.ForInstitutionAsync(command.UserId, institutionId, ct).ConfigureAwait(false);

        // Une révocation n'est jamais contournée par la connexion suivante, quelle que soit la source révoquée.
        if (existing.Any(a => a.RevokedAt is not null))
        {
            return Result.Success();
        }

        var endDate = AutomaticAffiliation.EndDate(today);
        var affiliation = existing.FirstOrDefault(a => a.Source == AffiliationSource.EmailDomain);
        if (affiliation is null)
        {
            affiliation = Affiliation.Create(
                command.UserId, institutionId, AffiliationStatus.Student, AffiliationSource.EmailDomain, today, endDate);
            store.Add(affiliation);
        }
        else if (!affiliation.Renew(endDate))
        {
            return Result.Success();
        }

        await events.PublishAsync(
            new AffiliationChangedV1(command.UserId, institutionId, AffiliationCodes.Granted, AffiliationCodes.EmailDomain),
            institutionId,
            ct).ConfigureAwait(false);
        await bus.PublishAsync(command.Audit with
        {
            ResourceType = "affiliation",
            ResourceId = affiliation.Id,
            ScopeUnitId = institutionId,
            After = JsonSerializer.Serialize(
                new { userId = command.UserId, institutionId, source = AffiliationCodes.EmailDomain, affiliation.EndDate },
                JsonSerializerOptions.Web),
        }).ConfigureAwait(false);

        return Result.Success();
    }
}
