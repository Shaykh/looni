using System.Globalization;
using Pnmt.SharedKernel;

namespace Pnmt.Infrastructure.Common.Http;

/// <summary>ETag faible <c>W/"&lt;version&gt;"</c> construit sur la version de ligne (Guide A5, A6).</summary>
public static class ETag
{
    private const string Prefix = "W/\"";

    public static string Format(uint version) =>
        string.Create(CultureInfo.InvariantCulture, $"{Prefix}{version}\"");

    public static Result<uint> ParseRequired(string? ifMatch)
    {
        if (string.IsNullOrWhiteSpace(ifMatch))
        {
            return new Error(
                ErrorCodes.ConcurrencyPreconditionRequired,
                "L'en-tête If-Match est obligatoire.",
                ErrorCategory.PreconditionRequired);
        }

        var value = ifMatch.Trim();
        if (value.Length > Prefix.Length
            && value.StartsWith(Prefix, StringComparison.Ordinal)
            && value.EndsWith('"')
            && uint.TryParse(value.AsSpan(Prefix.Length, value.Length - Prefix.Length - 1), NumberStyles.None, CultureInfo.InvariantCulture, out var version))
        {
            return version;
        }

        // Une valeur illisible ne peut correspondre à aucune version courante.
        return new Error(
            ErrorCodes.ConcurrencyStale,
            "La ressource a été modifiée entre-temps.",
            ErrorCategory.PreconditionFailed);
    }
}
