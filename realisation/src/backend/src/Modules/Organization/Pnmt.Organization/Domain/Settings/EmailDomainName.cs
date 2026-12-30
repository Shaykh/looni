using System.Text.RegularExpressions;

namespace Pnmt.Organization.Domain.Settings;

/// <summary>Forme canonique d'un nom de domaine de courriel.</summary>
public static partial class EmailDomainName
{
    public const int MaxLength = 253;

    /// <summary>Minuscules, sans espaces de bord ni <c>@</c> initial.</summary>
    public static string Normalize(string? value)
    {
        var domain = value?.Trim() ?? string.Empty;
        if (domain.StartsWith('@'))
        {
            domain = domain[1..];
        }

#pragma warning disable CA1308 // Les domaines sont enregistrés et comparés en minuscules.
        return domain.ToLowerInvariant();
#pragma warning restore CA1308
    }

    /// <param name="domain">Valeur déjà normalisée.</param>
    public static bool IsValid(string domain)
    {
        ArgumentNullException.ThrowIfNull(domain);
        return domain.Length <= MaxLength && Pattern().IsMatch(domain);
    }

    [GeneratedRegex(
        @"^([a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]([a-z0-9-]{0,61}[a-z0-9])?$",
        RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex Pattern();
}
