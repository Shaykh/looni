using Microsoft.Extensions.Configuration;

namespace Pnmt.Api.Commands;

/// <summary>
/// Configuration de <c>--seed-demo</c>, contrôlée avant toute écriture. Les mots de passe viennent de
/// l'environnement ; aucun message ne reprend leur valeur.
/// </summary>
public sealed class SeedSettings
{
    public const string EnabledKey = "Pnmt:Seed:Enabled";

    public const string NationalAdminPasswordKey = "PNMT_SEED_NATIONAL_ADMIN_PASSWORD";

    public const string AccountPasswordKey = "PNMT_SEED_ACCOUNT_PASSWORD";

    /// <summary>Longueur exigée par la politique du realm (RG-020).</summary>
    public const int PasswordMinLength = 12;

    private SeedSettings(string nationalAdminPassword, string accountPassword)
    {
        NationalAdminPassword = nationalAdminPassword;
        AccountPassword = accountPassword;
    }

    /// <summary>Mot de passe des deux administrateurs nationaux.</summary>
    public string NationalAdminPassword { get; }

    /// <summary>Mot de passe de tous les autres comptes.</summary>
    public string AccountPassword { get; }

    /// <summary>Configuration lue, ou motif du refus.</summary>
    public static (SeedSettings? Settings, string? Refusal) Read(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        if (!bool.TryParse(configuration[EnabledKey], out var enabled) || !enabled)
        {
            return (null, $"{EnabledKey} is not true (environment variable Pnmt__Seed__Enabled)");
        }

        var invalid = new[] { NationalAdminPasswordKey, AccountPasswordKey }
            .Where(key => configuration[key] is not { Length: >= PasswordMinLength } value
                || string.IsNullOrWhiteSpace(value))
            .ToArray();

        return invalid.Length > 0
            ? (null, $"{string.Join(" and ", invalid)}: missing or shorter than {PasswordMinLength} characters")
            : (new SeedSettings(configuration[NationalAdminPasswordKey]!, configuration[AccountPasswordKey]!), null);
    }
}
