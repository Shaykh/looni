using Microsoft.Extensions.Options;

namespace Pnmt.Access.Infrastructure;

/// <summary>Contrôle des clés ; le message nomme la configuration attendue, jamais une valeur.</summary>
public sealed class StudentNumberOptionsValidator : IValidateOptions<StudentNumberOptions>
{
    public ValidateOptionsResult Validate(string? name, StudentNumberOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!options.Keys.ContainsKey(options.ActiveKeyId))
        {
            return Fail(options.ActiveKeyId, "is missing");
        }

        Span<byte> key = stackalloc byte[StudentNumberOptions.KeyLength];
        foreach (var (id, value) in options.Keys)
        {
            if (id is < 1 or > byte.MaxValue)
            {
                return Fail(id, "has a key number outside 1..255");
            }

            var decoded = new byte[((value?.Length ?? 0) / 4 * 3) + 3];
            if (!Convert.TryFromBase64String(value ?? string.Empty, decoded, out var length)
                || length != key.Length)
            {
                return Fail(id, "is not a base64 key of 32 bytes");
            }
        }

        return ValidateOptionsResult.Success;
    }

    private static ValidateOptionsResult Fail(int id, string problem) => ValidateOptionsResult.Fail(
        $"Student number encryption key {StudentNumberOptions.SectionName}:Keys:{id} {problem}: provide 32 random "
        + $"bytes in base64 (environment variable Pnmt__StudentNumber__Keys__{id}).");
}
