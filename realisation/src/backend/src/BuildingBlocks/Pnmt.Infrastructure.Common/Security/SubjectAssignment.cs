namespace Pnmt.Infrastructure.Common.Security;

/// <summary>Affectation de rôle active en base au moment de la requête.</summary>
/// <param name="Role">Code de <see cref="Security.Role"/>.</param>
/// <param name="ScopeUnitId">
/// Unité dont la portée couvre aussi les descendants. Une portée nulle ne vaut accès global que pour
/// <see cref="Security.Role.NationalAdmin"/>.
/// </param>
public sealed record SubjectAssignment(string Role, Guid? ScopeUnitId);
