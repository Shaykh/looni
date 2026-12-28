// Un fichier par cas d'usage (Guide A4) : commande, validateur, handler.
#pragma warning disable MA0048
using System.Text.Json;
using FluentValidation;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.Organization.Application.Units;
using Pnmt.Organization.Domain;
using Pnmt.Organization.Domain.Settings;
using Pnmt.SharedKernel;

namespace Pnmt.Organization.Application.Settings;

/// <summary>
/// <c>updateInstitutionSettings</c> (US-005) : remplacement complet ; des champs obligatoires supplémentaires absents
/// sont vidés, des domaines de courriel absents sont conservés (RG-006).
/// </summary>
[Audited("organization.update-settings")]
public sealed record UpdateInstitutionSettingsCommand(
    Guid UnitId,
    string? IfMatch,
    IReadOnlyList<ValidationLevelDto>? ValidationLevels,
    AccessPolicyDto? DefaultAccessPolicy,
    IReadOnlyList<string>? EmailDomains,
    IReadOnlyList<string>? AdditionalRequiredFields);

public sealed class UpdateInstitutionSettingsValidator : AbstractValidator<UpdateInstitutionSettingsCommand>
{
    public UpdateInstitutionSettingsValidator()
    {
        RuleFor(c => c.ValidationLevels).NotNull().WithMessage("Valeur obligatoire.");
        RuleFor(c => c.ValidationLevels)
            .Must(levels => levels is null
                || levels.All(level => level is not null && SettingsCodes.IsCode<ValidationLevelKind>(level.Kind)))
            .WithMessage("Nature de niveau inconnue.");
        RuleFor(c => c.DefaultAccessPolicy).NotNull().WithMessage("Valeur obligatoire.");
        When(c => c.DefaultAccessPolicy is not null, () =>
        {
            RuleFor(c => c.DefaultAccessPolicy!.ViewLevel)
                .Must(SettingsCodes.IsCode<AccessLevel>).WithMessage("Niveau inconnu.")
                .OverridePropertyName("defaultAccessPolicy.viewLevel");
            RuleFor(c => c.DefaultAccessPolicy!.DownloadLevel)
                .Must(SettingsCodes.IsCode<AccessLevel>).WithMessage("Niveau inconnu.")
                .OverridePropertyName("defaultAccessPolicy.downloadLevel");
            RuleFor(c => c.DefaultAccessPolicy!.RecordVisibility)
                .Must(SettingsCodes.IsCode<RecordVisibility>).WithMessage("Visibilité inconnue.")
                .OverridePropertyName("defaultAccessPolicy.recordVisibility");
        });
    }
}

public static class UpdateInstitutionSettingsHandler
{
    private const string Resource = "institution-settings";

    public static async Task<Result<Versioned<InstitutionSettingsDto>>> Handle(
        UpdateInstitutionSettingsCommand command,
        IUnitStore units,
        IInstitutionSettingsStore store,
        IScopeGuard scope,
        ICurrentUser user,
        IAuditContext audit,
        TimeProvider clock,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(units);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(audit);
        ArgumentNullException.ThrowIfNull(clock);

        audit.SetResource(Resource, command.UnitId);
        audit.SetScope(command.UnitId);
        var found = await InstitutionLookup.FindSettingsAsync(command.UnitId, units, store, scope, ct).ConfigureAwait(false);
        if (found.IsFailure)
        {
            return found.Error;
        }

        var settings = found.Value;
        var fresh = Preconditions.IfMatch(command.IfMatch, settings.Version);
        if (fresh.IsFailure)
        {
            return fresh.Error;
        }

        // RG-006 : les domaines ouvrent une affiliation automatique ; national-admin seul les change.
        var current = settings.EmailDomains.Select(domain => domain.Domain).ToArray();
        if (command.EmailDomains is { } requested
            && !user.UsableRoles.Contains(Role.NationalAdmin, StringComparer.Ordinal)
            && !current.ToHashSet(StringComparer.Ordinal).SetEquals(requested.Select(EmailDomainName.Normalize)))
        {
            return OrganizationErrors.AccessDenied;
        }

        var policy = command.DefaultAccessPolicy!;
        var unitIds = await units.InstitutionUnitIdsAsync(command.UnitId, ct).ConfigureAwait(false);
        audit.SetBefore(InstitutionSettingsDto.From(settings));
        var replaced = settings.Replace(
            new SettingsDefinition(
                [.. command.ValidationLevels!.Select(level => new ValidationLevel(
                    level.Order, SettingsCodes.Parse<ValidationLevelKind>(level.Kind!), level.UnitId))],
                new DefaultAccessPolicy(
                    SettingsCodes.Parse<AccessLevel>(policy.ViewLevel!),
                    SettingsCodes.Parse<AccessLevel>(policy.DownloadLevel!),
                    SettingsCodes.Parse<RecordVisibility>(policy.RecordVisibility!),
                    policy.LicenseCode),
                command.EmailDomains ?? current,
                command.AdditionalRequiredFields ?? [],
                HasEmbargo: policy.Embargo is { ValueKind: not JsonValueKind.Null }),
            unitIds,
            clock.GetUtcNow());
        if (replaced.IsFailure)
        {
            return replaced.Error;
        }

        await store.SaveAsync(ct).ConfigureAwait(false);
        var after = InstitutionSettingsDto.From(settings);
        audit.SetAfter(after);
        return new Versioned<InstitutionSettingsDto>(after, settings.Version);
    }
}
