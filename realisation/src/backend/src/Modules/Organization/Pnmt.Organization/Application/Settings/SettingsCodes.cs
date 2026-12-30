using System.Text.Json;
using Pnmt.Organization.Domain.Settings;

namespace Pnmt.Organization.Application.Settings;

/// <summary>Codes du contrat des énumérations du paramétrage (les mêmes qu'en base).</summary>
internal static class SettingsCodes
{
    public static string ToCode<T>(T value)
        where T : struct, Enum => JsonNamingPolicy.SnakeCaseLower.ConvertName(value.ToString());

    public static bool IsCode<T>(string? code)
        where T : struct, Enum =>
        Enum.GetValues<T>().Any(value => string.Equals(ToCode(value), code, StringComparison.Ordinal));

    public static T Parse<T>(string code)
        where T : struct, Enum =>
        Enum.GetValues<T>().Single(value => string.Equals(ToCode(value), code, StringComparison.Ordinal));
}
