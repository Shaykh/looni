// Un fichier par cas d'usage (Guide A4) : commande, validateur, handler.
#pragma warning disable MA0048
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Organization.Domain.Disciplines;
using Pnmt.SharedKernel;

namespace Pnmt.Organization.Application.Disciplines;

/// <summary><c>createDiscipline</c> (US-016) ; active par défaut.</summary>
[Audited("organization.create-discipline")]
public sealed record CreateDisciplineCommand(Guid? ParentId, string? Code, string? Label, bool? Active);

public static class CreateDisciplineHandler
{
    public static async Task<Result<DisciplineDto>> Handle(
        CreateDisciplineCommand command,
        IDisciplineStore disciplines,
        IDisciplineHierarchy hierarchy,
        IAuditContext audit,
        TimeProvider clock,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(disciplines);
        ArgumentNullException.ThrowIfNull(hierarchy);
        ArgumentNullException.ThrowIfNull(audit);
        ArgumentNullException.ThrowIfNull(clock);

        var parent = command.ParentId is { } parentId
            ? await hierarchy.LockAndFindParentAsync(parentId, ct).ConfigureAwait(false)
            : null;
        var created = Discipline.Create(
            command.Code!, command.Label!, command.ParentId, parent, command.Active ?? true, clock.GetUtcNow());
        if (created.IsFailure)
        {
            return created.Error;
        }

        var discipline = created.Value;
        disciplines.Add(discipline);
        audit.SetResource("discipline", discipline.Id);
        audit.SetAfter(DisciplineDto.AuditState(discipline));
        return DisciplineDto.From(discipline);
    }
}
