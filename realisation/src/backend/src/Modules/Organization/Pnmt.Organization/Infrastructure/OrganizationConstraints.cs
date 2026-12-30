using Pnmt.Organization.Domain;
using Pnmt.SharedKernel;

namespace Pnmt.Organization.Infrastructure;

/// <summary>
/// Noms des contraintes d'unicité du schéma, et erreur de chacune : à passer à
/// <c>UniqueViolation.GuardAsync</c> autour de l'appel du bus.
/// </summary>
public static class OrganizationConstraints
{
    public const string InstitutionName = "ux_unit_institution_name";
    public const string InstitutionAcronym = "ux_unit_institution_acronym";
    public const string SiblingName = "ux_unit_parent_name";
    public const string EmailDomain = "pk_institution_email_domain";
    public const string DisciplineCode = "ux_discipline_code";

    public static IReadOnlyDictionary<string, Error> Errors { get; } = new Dictionary<string, Error>(StringComparer.Ordinal)
    {
        [InstitutionName] = OrganizationErrors.Duplicate,
        [InstitutionAcronym] = OrganizationErrors.Duplicate,
        [SiblingName] = OrganizationErrors.Duplicate,
        [EmailDomain] = OrganizationErrors.EmailDomainTaken,
        [DisciplineCode] = OrganizationErrors.DuplicateDisciplineCode,
    };
}
