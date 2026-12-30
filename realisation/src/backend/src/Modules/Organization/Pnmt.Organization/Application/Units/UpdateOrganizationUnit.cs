// Un fichier par cas d'usage (Guide A4) : commande, validateur, handler.
#pragma warning disable MA0048
using FluentValidation;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.Organization.Contracts.IntegrationEvents;
using Pnmt.Organization.Domain;
using Pnmt.Organization.Domain.Units;
using Pnmt.SharedKernel;

namespace Pnmt.Organization.Application.Units;

/// <summary><c>updateOrganizationUnit</c> (US-001, US-002) ; une valeur absente n'est pas modifiée.</summary>
[Audited("organization.update-unit")]
public sealed record UpdateOrganizationUnitCommand(
    Guid UnitId,
    string? IfMatch,
    string? Name,
    string? Acronym,
    Guid? ParentId,
    bool? Active,
    DateOnly? ValidTo,
    string? City,
    string? Website,
    string? ChangeReason);

public sealed class UpdateOrganizationUnitValidator : AbstractValidator<UpdateOrganizationUnitCommand>
{
    public UpdateOrganizationUnitValidator() =>
        RuleFor(c => c.Website).Must(WebsiteRules.IsValid).WithMessage(WebsiteRules.Message);
}

public static class UpdateOrganizationUnitHandler
{
    public static async Task<Result<Versioned<OrganizationUnitDto>>> Handle(
        UpdateOrganizationUnitCommand command,
        IUnitTree tree,
        IUnitStore units,
        IScopeGuard scope,
        ICurrentUser user,
        IIntegrationEventPublisher events,
        IAuditContext audit,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(units);
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(audit);

        audit.SetResource(UnitAudit.Resource, command.UnitId);
        await tree.LockAsync(ct).ConfigureAwait(false);
        var unit = await units.FindAsync(command.UnitId, ct).ConfigureAwait(false);
        if (unit is null)
        {
            return OrganizationErrors.UnitNotFound;
        }

        audit.SetScope(unit.Id);
        var allowed = await CheckRightsAsync(command, unit, scope, user, ct).ConfigureAwait(false);
        if (allowed.IsFailure)
        {
            return allowed.Error;
        }

        var fresh = Preconditions.IfMatch(command.IfMatch, unit.Version);
        if (fresh.IsFailure)
        {
            return fresh.Error;
        }

        audit.SetBefore(UnitAudit.State(unit));
        var updated = await tree.UpdateAsync(unit.Id, ToUpdate(command), user.UserId, ct).ConfigureAwait(false);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        var change = updated.Value;
        audit.SetAfter(UnitAudit.State(change.Unit));
        // Ville et site seuls, ou aucune différence : ni renommage, ni déplacement, ni (dés)activation (catalogue §4.1).
        if (change.Changes.Count > 0)
        {
            await events.PublishAsync(
                new OrganizationUnitUpdatedV1(change.Unit.Id, change.Changes, change.PreviousParentId, change.NewParentId),
                change.Unit.Id,
                ct).ConfigureAwait(false);
        }

        return new Versioned<OrganizationUnitDto>(OrganizationUnitDto.From(change.Unit), change.Unit.Version);
    }

    private static UnitUpdate ToUpdate(UpdateOrganizationUnitCommand command) => new()
    {
        Name = command.Name,
        Acronym = command.Acronym,
        ParentId = command.ParentId,
        Active = command.Active,
        ValidTo = command.ValidTo,
        City = command.City,
        Website = command.Website,
        Reason = command.ChangeReason,
    };

    // Portée de l'unité et du nouveau parent (H5) ; un établissement exige en plus POL-001.
    private static async Task<Result> CheckRightsAsync(
        UpdateOrganizationUnitCommand command,
        OrganizationUnit unit,
        IScopeGuard scope,
        ICurrentUser user,
        CancellationToken ct)
    {
        var inScope = await scope.CheckAsync(unit.Id, ct).ConfigureAwait(false);
        if (inScope.IsSuccess && command.ParentId is { } parentId && parentId != unit.ParentId)
        {
            inScope = await scope.CheckAsync(parentId, ct).ConfigureAwait(false);
        }

        if (inScope.IsFailure)
        {
            return inScope;
        }

        return unit.IsRoot && !user.UsableRoles.Contains(Role.NationalAdmin, StringComparer.Ordinal)
            ? OrganizationErrors.AccessDenied
            : Result.Success();
    }
}
