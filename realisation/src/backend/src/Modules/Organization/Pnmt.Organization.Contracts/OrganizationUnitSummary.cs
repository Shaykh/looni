namespace Pnmt.Organization.Contracts;

/// <param name="Id">Unité.</param>
/// <param name="ParentId">Parent ; absent pour un établissement.</param>
/// <param name="InstitutionId">Établissement racine.</param>
/// <param name="Type">Code du contrat (<c>university</c>, <c>ufr</c>, <c>research_team</c>...).</param>
/// <param name="Name">Nom courant.</param>
/// <param name="Acronym">Sigle.</param>
/// <param name="Active">Non désactivée.</param>
public sealed record OrganizationUnitSummary(
    Guid Id, Guid? ParentId, Guid InstitutionId, string Type, string Name, string? Acronym, bool Active);
