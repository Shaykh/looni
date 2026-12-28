// Un fichier par cas d'usage (Guide A4) : commande, validateur, handler.
#pragma warning disable MA0048
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Organization.Domain;
using Pnmt.SharedKernel;

namespace Pnmt.Organization.Application.Disciplines;

/// <summary>
/// <c>updateDiscipline</c> (US-016). <c>parentId</c> et <c>active</c> absents sont conservés ;
/// <c>parentId</c> nul détache la discipline.
/// </summary>
[Audited("organization.update-discipline")]
public sealed record UpdateDisciplineCommand(
    Guid DisciplineId, bool ParentIdProvided, Guid? ParentId, string? Code, string? Label, bool? Active);

public static class UpdateDisciplineHandler
{
    public static async Task<Result<DisciplineDto>> Handle(
        UpdateDisciplineCommand command,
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

        audit.SetResource("discipline", command.DisciplineId);
        // Le verrou du référentiel est pris avant toute lecture qui conditionne l'écriture.
        var requested = command.ParentIdProvided && command.ParentId is { } parentId
            ? await hierarchy.LockAndFindParentAsync(parentId, ct).ConfigureAwait(false)
            : null;
        var discipline = await disciplines.FindAsync(command.DisciplineId, ct).ConfigureAwait(false);
        if (discipline is null)
        {
            return OrganizationErrors.DisciplineNotFound;
        }

        var target = command.ParentIdProvided ? command.ParentId : discipline.ParentId;
        if (!command.ParentIdProvided && target is { } current)
        {
            requested = await hierarchy.LockAndFindParentAsync(current, ct).ConfigureAwait(false);
        }

        audit.SetBefore(DisciplineDto.AuditState(discipline));
        var updated = discipline.Update(
            command.Code!, command.Label!, target, requested, command.Active ?? discipline.Active, clock.GetUtcNow());
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        audit.SetAfter(DisciplineDto.AuditState(discipline));
        return DisciplineDto.From(discipline);
    }
}
