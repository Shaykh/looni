namespace Pnmt.Organization.Domain.Settings;

/// <summary>Paramétrage demandé (contrat : <c>InstitutionSettings</c>), qui remplace l'existant.</summary>
/// <param name="ValidationLevels">Circuit de validation.</param>
/// <param name="DefaultAccessPolicy">Diffusion par défaut.</param>
/// <param name="EmailDomains">Domaines de courriel de l'établissement.</param>
/// <param name="AdditionalRequiredFields">Champs obligatoires supplémentaires.</param>
/// <param name="HasEmbargo">La demande porte un embargo par défaut : toujours refusé (H7).</param>
public sealed record SettingsDefinition(
    IReadOnlyList<ValidationLevel> ValidationLevels,
    DefaultAccessPolicy DefaultAccessPolicy,
    IReadOnlyList<string> EmailDomains,
    IReadOnlyList<string> AdditionalRequiredFields,
    bool HasEmbargo = false);
