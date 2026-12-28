namespace Pnmt.Infrastructure.Common.Security;

/// <summary>Affiliation active au moment de la requête (Sécurité §3.2).</summary>
/// <param name="InstitutionId">Établissement.</param>
/// <param name="Status">Code du contrat : <c>student</c>, <c>staff</c>, <c>researcher</c>, <c>alumni</c>.</param>
/// <param name="Source">Code du contrat : <c>email_domain</c>, <c>manual</c>, <c>federation</c>, ou <c>role</c> (implicite, RG-037).</param>
/// <param name="EndDate">Dernier jour de validité ; absent si sans échéance.</param>
public sealed record SubjectAffiliation(Guid InstitutionId, string Status, string Source, DateOnly? EndDate);
