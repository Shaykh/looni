using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Pnmt.Access.Infrastructure.Configurations;

/// <summary>Énumérations du domaine enregistrées sous leur code du contrat (<c>email_domain</c>).</summary>
internal static class Codes
{
    public static string Of<TEnum>(TEnum value)
        where TEnum : struct, Enum => JsonNamingPolicy.SnakeCaseLower.ConvertName(value.ToString());

    public static TEnum Parse<TEnum>(string code)
        where TEnum : struct, Enum => Enum.Parse<TEnum>(code.Replace("_", string.Empty, StringComparison.Ordinal), ignoreCase: true);

    public static PropertyBuilder<TEnum> HasCode<TEnum>(this PropertyBuilder<TEnum> property)
        where TEnum : struct, Enum
    {
        property.HasConversion(value => Of(value), code => Parse<TEnum>(code)).HasMaxLength(20);
        return property;
    }

    /// <summary>Contrainte <c>CHECK</c> : la colonne ne prend que les codes donnés.</summary>
    public static string In(string column, IEnumerable<string> codes) =>
        $"{column} IN ({string.Join(", ", codes.Select(code => $"'{code}'"))})";

    public static string In<TEnum>(string column)
        where TEnum : struct, Enum => In(column, Enum.GetValues<TEnum>().Select(Of));
}
