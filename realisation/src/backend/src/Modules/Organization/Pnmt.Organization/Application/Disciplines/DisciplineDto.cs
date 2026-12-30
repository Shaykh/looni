using Pnmt.Organization.Domain.Disciplines;

namespace Pnmt.Organization.Application.Disciplines;

/// <summary>Schéma <c>Discipline</c> du contrat.</summary>
public sealed record DisciplineDto(Guid Id, Guid? ParentId, string Code, string Label, bool Active)
{
    internal static DisciplineDto From(Discipline discipline) =>
        new(discipline.Id, discipline.ParentId, discipline.Code, discipline.Label, discipline.Active);

    internal static object AuditState(Discipline discipline) =>
        new { discipline.ParentId, discipline.Code, discipline.Label, discipline.Active };
}
