using Pnmt.Access.Domain.Roles;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Scheduling;

namespace Pnmt.Access.Application.Jobs;

/// <summary>
/// Ce que les traitements d'échéance lisent : les lots d'éléments à traiter, triés par identifiant et postérieurs au
/// curseur, au plus <see cref="DailyJob.BatchSize"/>.
/// </summary>
public interface IExpiryStore
{
    /// <summary>Prestataires non désactivés dont la date de fin de compte est atteinte (RG-023).</summary>
    Task<IReadOnlyList<DailyJobItem>> ProvidersToDisableAsync(DateOnly today, Guid after, CancellationToken ct);

    /// <summary>Autres comptes non désactivés, échus, pas encore recopiés pour cette date de fin.</summary>
    Task<IReadOnlyList<DailyJobItem>> AccountsToSyncAsync(DateOnly today, Guid after, CancellationToken ct);

    /// <summary>Affectations non révoquées dont le dernier jour de validité est passé.</summary>
    Task<IReadOnlyList<DailyJobItem>> AssignmentsToRevokeAsync(DateOnly today, Guid after, CancellationToken ct);

    /// <summary>Affiliations non révoquées, échues, dont l'échéance n'est pas encore publiée.</summary>
    Task<IReadOnlyList<DailyJobItem>> AffiliationsToExpireAsync(DateOnly today, Guid after, CancellationToken ct);

    /// <summary>Affiliations non révoquées à 30 jours au plus de l'échéance, sans préavis pour cette date.</summary>
    Task<IReadOnlyList<DailyJobItem>> AffiliationsToNotifyAsync(DateOnly today, Guid after, CancellationToken ct);

    /// <summary>Demandes décidées depuis 30 jours ou plus qui portent encore un numéro d'étudiant (RG-039).</summary>
    Task<IReadOnlyList<DailyJobItem>> StudentNumbersToEraseAsync(DateOnly today, Guid after, CancellationToken ct);

    /// <summary>
    /// Comptes de prestataire non désactivés, suspendus compris, au sens de la désactivation, à 30 jours au plus de leur date de fin encore à
    /// venir, sans préavis pour cette date.
    /// </summary>
    Task<IReadOnlyList<DailyJobItem>> ProvidersToNotifyAsync(DateOnly today, Guid after, CancellationToken ct);

    /// <summary>
    /// Affectation qui fait du compte un prestataire (en cours d'abord, sinon la dernière échue) ; elle donne la
    /// portée du préavis.
    /// </summary>
    Task<RoleAssignment?> FindProviderAssignmentAsync(Guid userId, CancellationToken ct);

    Task<bool> IsMarkedAsync(Guid userId, string kind, DateOnly endDate, CancellationToken ct);

    void Add(AccountExpiryMark mark);

    Task<RoleAssignment?> FindAssignmentAsync(Guid assignmentId, CancellationToken ct);
}
