using Pnmt.Organization.Domain.Settings;

namespace Pnmt.Organization.Application.Settings;

/// <summary>Schéma <c>InstitutionSettings</c> du contrat.</summary>
public sealed record InstitutionSettingsDto(
    IReadOnlyList<ValidationLevelDto> ValidationLevels,
    AccessPolicyDto DefaultAccessPolicy,
    IReadOnlyList<string> EmailDomains,
    IReadOnlyList<string> AdditionalRequiredFields)
{
    internal static InstitutionSettingsDto From(InstitutionSettings settings) => new(
        [.. settings.ValidationLevels.Select(level =>
            new ValidationLevelDto(level.Order, SettingsCodes.ToCode(level.Kind), level.UnitId))],
        new AccessPolicyDto(
            SettingsCodes.ToCode(settings.DefaultAccessPolicy.ViewLevel),
            SettingsCodes.ToCode(settings.DefaultAccessPolicy.DownloadLevel),
            SettingsCodes.ToCode(settings.DefaultAccessPolicy.RecordVisibility),
            settings.DefaultAccessPolicy.LicenseCode),
        [.. settings.EmailDomains.Select(domain => domain.Domain).Order(StringComparer.Ordinal)],
        settings.AdditionalRequiredFields);
}
