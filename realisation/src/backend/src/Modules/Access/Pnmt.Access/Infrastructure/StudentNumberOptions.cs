using Microsoft.Extensions.Options;

namespace Pnmt.Access.Infrastructure;

/// <summary>
/// Section <c>Pnmt:StudentNumber</c> : clés AES de 256 bits en base64, numérotées pour permettre leur
/// remplacement. Secrets, hors dépôt.
/// </summary>
public sealed class StudentNumberOptions
{
    public const string SectionName = "Pnmt:StudentNumber";

    public const int KeyLength = 32;

    /// <summary>Clé qui chiffre ; les autres ne servent qu'à relire.</summary>
    public int ActiveKeyId { get; set; } = 1;

    public IDictionary<int, string> Keys { get; } = new Dictionary<int, string>();
}
