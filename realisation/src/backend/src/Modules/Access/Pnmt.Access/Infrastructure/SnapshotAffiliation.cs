namespace Pnmt.Access.Infrastructure;

/// <param name="InstitutionId">Établissement.</param>
/// <param name="Status">Code du statut.</param>
/// <param name="Source">Code de la source.</param>
/// <param name="StartDate">Premier jour de validité.</param>
/// <param name="EndDate">Dernier jour de validité.</param>
public sealed record SnapshotAffiliation(
    Guid InstitutionId, string Status, string Source, DateOnly StartDate, DateOnly? EndDate);
