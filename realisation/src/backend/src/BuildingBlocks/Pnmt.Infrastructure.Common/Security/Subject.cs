namespace Pnmt.Infrastructure.Common.Security;

/// <summary>
/// Utilisateur de la requête, lu en base. Un compte suspendu, désactivé ou échu garde son identifiant mais n'a ni
/// affectation ni affiliation.
/// </summary>
public sealed record Subject(
    Guid UserId, IReadOnlyList<SubjectAssignment> Assignments, IReadOnlyList<SubjectAffiliation> Affiliations)
{
    /// <summary>Affectations exerçables : un rôle sensible exige le second facteur (D2, RG-019).</summary>
    public IEnumerable<SubjectAssignment> UsableAssignments(bool hasMfa) =>
        Assignments.Where(assignment => hasMfa || !Role.RequiresSecondFactor(assignment.Role));
}
