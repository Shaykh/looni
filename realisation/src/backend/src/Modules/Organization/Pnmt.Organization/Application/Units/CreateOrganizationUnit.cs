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

/// <summary><c>createOrganizationUnit</c> (US-002, US-003).</summary>
[Audited("organization.create-unit")]
public sealed record CreateOrganizationUnitCommand(
    Guid ParentId, string? Type, string? Name, string? Acronym, DateOnly? ValidFrom);

public sealed class CreateOrganizationUnitValidator : AbstractValidator<CreateOrganizationUnitCommand>
{
    public CreateOrganizationUnitValidator() =>
        RuleFor(c => c.Type)
            .Must(code => Enum.GetValues<UnitType>().Any(type => string.Equals(type.ToCode(), code, StringComparison.Ordinal)))
            .WithMessage("Type d'unité inconnu.");
}

public static class CreateOrganizationUnitHandler
{
    public static async Task<Result<OrganizationUnitDto>> Handle(
        CreateOrganizationUnitCommand command,
        IUnitTree tree,
        IUnitStore units,
        IScopeGuard scope,
        IIntegrationEventPublisher events,
        IAuditContext audit,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(units);
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(audit);

        // Refus : la ressource tracée est le parent, seule unité existante.
        audit.SetResource(UnitAudit.Resource, command.ParentId);
        await tree.LockAsync(ct).ConfigureAwait(false);
        var parent = await units.FindAsync(command.ParentId, ct).ConfigureAwait(false);
        if (parent is null)
        {
            return OrganizationErrors.UnitNotFound;
        }

        audit.SetScope(parent.Id);
        var inScope = await scope.CheckAsync(parent.Id, ct).ConfigureAwait(false);
        if (inScope.IsFailure)
        {
            return inScope.Error;
        }

        var created = await tree.CreateChildAsync(
            parent.Id,
            new NewUnit(UnitTypeCodes.Parse(command.Type!), command.Name!, command.Acronym, command.ValidFrom),
            ct).ConfigureAwait(false);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var unit = created.Value;
        audit.SetResource(UnitAudit.Resource, unit.Id);
        audit.SetScope(unit.Id);
        audit.SetAfter(UnitAudit.State(unit));
        await events.PublishAsync(
            new OrganizationUnitCreatedV1(unit.Id, unit.ParentId, unit.InstitutionId, unit.Type.ToCode(), unit.Name),
            unit.Id,
            ct).ConfigureAwait(false);

        return OrganizationUnitDto.From(unit);
    }
}
