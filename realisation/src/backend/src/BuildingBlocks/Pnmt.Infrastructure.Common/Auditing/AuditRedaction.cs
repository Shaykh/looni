using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Pnmt.Infrastructure.Common.Auditing;

/// <summary>
/// Sérialise un état avant/après en masquant les secrets et les numéros d'étudiant (Sécurité §10), avant que le
/// message d'audit ne soit construit : la valeur n'est écrite nulle part.
/// </summary>
internal static class AuditRedaction
{
    public const string Mask = "[redacted]";

    // Comparés au nom de propriété sans séparateurs, sans tenir compte de la casse.
    private static readonly string[] SensitiveNames =
    [
        "password", "passwd", "pwd", "motdepasse", "secret", "token", "apikey", "privatekey", "authorization",
        "credential", "cookie", "otp", "studentnumber", "numeroetudiant",
    ];

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static string Serialize(object state)
    {
        ArgumentNullException.ThrowIfNull(state);

        if (JsonSerializer.SerializeToNode(state, state.GetType(), Options) is not JsonObject root)
        {
            // Une valeur isolée n'a pas de nom : rien ne permettrait de reconnaître un secret.
            throw new ArgumentException("The audited state must serialize to a JSON object.", nameof(state));
        }

        Redact(root);
        return root.ToJsonString(Options);
    }

    private static void Redact(JsonNode node)
    {
        switch (node)
        {
            case JsonObject properties:
                foreach (var (name, value) in properties.ToArray())
                {
                    if (value is null)
                    {
                        continue;
                    }

                    if (IsSensitive(name) || IsToken(value))
                    {
                        properties[name] = Mask;
                    }
                    else
                    {
                        Redact(value);
                    }
                }

                break;
            case JsonArray items:
                for (var index = 0; index < items.Count; index++)
                {
                    if (items[index] is not { } item)
                    {
                        continue;
                    }

                    if (IsToken(item))
                    {
                        items[index] = Mask;
                    }
                    else
                    {
                        Redact(item);
                    }
                }

                break;
        }
    }

    private static bool IsSensitive(string name)
    {
        var normalized = name.Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal);
        return SensitiveNames.Any(sensitive => normalized.Contains(sensitive, StringComparison.OrdinalIgnoreCase));
    }

    // Jeton reconnaissable à sa forme (JWT ou en-tête Bearer), quel que soit le nom de la propriété.
    private static bool IsToken(JsonNode value) =>
        value is JsonValue scalar
        && scalar.TryGetValue<string>(out var text)
        && (text.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
            || (text.StartsWith("eyJ", StringComparison.Ordinal) && text.Count(character => character == '.') >= 2));
}
