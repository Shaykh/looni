using System.ComponentModel;
using Pnmt.Access.Application.Affiliations;
using Pnmt.Infrastructure.Common.Security;

namespace Pnmt.Access.Infrastructure;

/// <summary>
/// Ce qui est mis en cache pour un <c>sub</c> : des identifiants, des codes et des dates, jamais un courriel ni un
/// nom. Les échéances sont évaluées à chaque requête par <see cref="Evaluate"/>, pas figées dans le cache.
/// </summary>
/// <param name="UserId">Absent si aucun profil ne porte ce <c>sub</c>.</param>
/// <param name="Active">Ni suspendu ni désactivé.</param>
/// <param name="AccountEndDate">Plus aucun droit à partir de ce jour (RG-023).</param>
/// <param name="Assignments">Affectations non révoquées.</param>
/// <param name="Affiliations">Affiliations non révoquées.</param>
/// <param name="LastAuthentication">Dernière authentification traitée pour l'affiliation automatique.</param>
/// <param name="SecondFactorSeen">Une connexion avec second facteur est déjà enregistrée (RG-027).</param>
[ImmutableObject(true)]
public sealed record SubjectSnapshot(
    Guid? UserId,
    bool Active,
    DateOnly? AccountEndDate,
    IReadOnlyList<SnapshotAssignment> Assignments,
    IReadOnlyList<SnapshotAffiliation> Affiliations,
    DateTimeOffset? LastAuthentication = null,
    bool SecondFactorSeen = false)
{
    public static SubjectSnapshot Unknown { get; } = new(UserId: null, Active: false, AccountEndDate: null, [], []);

    /// <returns>Sujet à l'instant <paramref name="now"/> ; <c>null</c> sans profil.</returns>
    public Subject? Evaluate(DateTimeOffset now)
    {
        if (UserId is not { } userId)
        {
            return null;
        }

        // Abidjan est en UTC : la date du jour est la date UTC.
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        if (!Active || AccountEndDate <= today)
        {
            return new Subject(userId, [], []);
        }

        var assignments = Assignments
            .Where(assignment => assignment.EndDate is not { } end || end >= today)
            .ToArray();
        var recorded = Affiliations
            .Where(affiliation => affiliation.StartDate <= today
                && (affiliation.EndDate is not { } end || end >= today))
            .Select(affiliation => new SubjectAffiliation(
                affiliation.InstitutionId, affiliation.Status, affiliation.Source, affiliation.EndDate));
        var implicitLinks = ImplicitAffiliations
            .From(assignments
                .Where(assignment => assignment.InstitutionId is not null
                    && ImplicitAffiliations.IsManagementRole(assignment.Role))
                .Select(assignment => (assignment.InstitutionId!.Value, assignment.EndDate)))
            .Select(link => new SubjectAffiliation(
                link.InstitutionId, ImplicitAffiliations.Status, ImplicitAffiliations.Source, link.EndDate));

        return new Subject(
            userId,
            [.. assignments.Select(assignment => new SubjectAssignment(assignment.Role, assignment.ScopeUnitId))],
            [.. recorded, .. implicitLinks]);
    }
}
