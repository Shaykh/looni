using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Access.Domain;
using Pnmt.Access.Domain.Affiliations;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.Organization.Contracts;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Affiliations;

public static class RequestAffiliationHandler
{
    public static async Task<Result<RequestedAffiliation>> Handle(
        RequestAffiliationCommand command,
        IAffiliationStore store,
        IStudentNumberProtector protector,
        IOrganizationModule organization,
        ICurrentUser user,
        IIntegrationEventPublisher events,
        IAuditContext audit,
        TimeProvider clock,
        CancellationToken ct)
    {
        // La politique POL-034 garantit un profil.
        var userId = user.UserId!.Value;
        if (!await organization.IsActiveInstitutionAsync(command.InstitutionId, ct).ConfigureAwait(false))
        {
            return AccessErrors.Invalid("institutionId", "Établissement inconnu ou inactif.");
        }

        // L'index unique partiel tranche les demandes simultanées ; ce contrôle évite l'erreur dans le cas courant.
        if (await store.HasPendingRequestAsync(userId, command.InstitutionId, ct).ConfigureAwait(false))
        {
            return AccessErrors.AffiliationRequestPending;
        }

        var id = Guid.CreateVersion7();
        var studentNumber = string.IsNullOrWhiteSpace(command.StudentNumber)
            ? null
            : protector.Protect(id, command.StudentNumber.Trim());
        var request = AffiliationRequest.Submit(
            id,
            userId,
            command.InstitutionId,
            AffiliationCodes.ToStatus(command.Status),
            studentNumber,
            string.IsNullOrWhiteSpace(command.Comment) ? null : command.Comment.Trim(),
            clock.GetUtcNow());
        store.Add(request);

        audit.SetResource("affiliation-request", id);
        audit.SetScope(command.InstitutionId);
        audit.SetAfter(new { userId, command.InstitutionId, affiliationStatus = command.Status });
        await events.PublishAsync(
            new AffiliationRequestedV1(id, userId, command.InstitutionId, command.Status), command.InstitutionId, ct)
            .ConfigureAwait(false);

        return new RequestedAffiliation(user.Subject!, id);
    }
}
