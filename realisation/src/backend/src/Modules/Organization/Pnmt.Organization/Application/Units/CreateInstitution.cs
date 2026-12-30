// Un fichier par cas d'usage (Guide A4) : commande, validateur, handler.
#pragma warning disable MA0048
using FluentValidation;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Organization.Application.Settings;
using Pnmt.Organization.Contracts.IntegrationEvents;
using Pnmt.Organization.Domain.Settings;
using Pnmt.Organization.Domain.Units;
using Pnmt.SharedKernel;

namespace Pnmt.Organization.Application.Units;

/// <summary><c>createInstitution</c> (US-001).</summary>
[Audited("organization.create-institution")]
public sealed record CreateInstitutionCommand(
    string? Name,
    string? Acronym,
    string? Type,
    string? Sector,
    string? City,
    string? Website,
    IReadOnlyList<string>? EmailDomains);

public sealed class CreateInstitutionValidator : AbstractValidator<CreateInstitutionCommand>
{
    public CreateInstitutionValidator()
    {
        RuleFor(c => c.Type)
            .Must(code => Enum.GetValues<UnitType>()
                .Where(UnitHierarchy.IsInstitutionType)
                .Any(type => string.Equals(type.ToCode(), code, StringComparison.Ordinal)))
            .WithMessage("Un établissement est une université, une école ou un institut.");
        RuleFor(c => c.Sector)
            .Must(code => Enum.GetValues<Sector>().Any(sector => string.Equals(sector.ToCode(), code, StringComparison.Ordinal)))
            .WithMessage("Secteur inconnu.");
        RuleFor(c => c.Website).Must(WebsiteRules.IsValid).WithMessage(WebsiteRules.Message);
        RuleFor(c => c.EmailDomains)
            .Must(domains => domains is null || domains.All(domain => EmailDomainName.IsValid(EmailDomainName.Normalize(domain))))
            .WithMessage("Nom de domaine invalide.");
    }
}

public static class CreateInstitutionHandler
{
    public static async Task<Result<OrganizationUnitDto>> Handle(
        CreateInstitutionCommand command,
        IUnitTree tree,
        IInstitutionSettingsStore settingsStore,
        IIntegrationEventPublisher events,
        IAuditContext audit,
        TimeProvider clock,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(settingsStore);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(audit);
        ArgumentNullException.ThrowIfNull(clock);

        var created = await tree.CreateInstitutionAsync(
            new NewInstitution(
                UnitTypeCodes.Parse(command.Type!),
                command.Name!,
                command.Acronym!,
                SectorCodes.Parse(command.Sector!),
                command.City,
                command.Website),
            ct).ConfigureAwait(false);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var unit = created.Value;
        var settings = InstitutionSettings.CreateDefault(unit.Id, command.EmailDomains ?? [], clock.GetUtcNow());
        if (settings.IsFailure)
        {
            return settings.Error;
        }

        settingsStore.Add(settings.Value);

        audit.SetResource(UnitAudit.Resource, unit.Id);
        audit.SetScope(unit.Id);
        audit.SetAfter(new
        {
            unit = UnitAudit.State(unit),
            emailDomains = settings.Value.EmailDomains.Select(domain => domain.Domain).ToArray(),
        });
        await events.PublishAsync(
            new OrganizationUnitCreatedV1(unit.Id, unit.ParentId, unit.InstitutionId, unit.Type.ToCode(), unit.Name),
            unit.Id,
            ct).ConfigureAwait(false);

        return OrganizationUnitDto.From(unit);
    }
}
