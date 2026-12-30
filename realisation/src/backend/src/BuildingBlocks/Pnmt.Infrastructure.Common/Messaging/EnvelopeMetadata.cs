using System.Globalization;
using System.Reflection;

namespace Pnmt.Infrastructure.Common.Messaging;

/// <summary>Champs de l'enveloppe déduits du type de message.</summary>
internal static class EnvelopeMetadata
{
    public static int ParseVersion(string messageName)
    {
        var suffix = messageName.LastIndexOf(".v", StringComparison.Ordinal);
        return suffix >= 0
            && int.TryParse(messageName.AsSpan(suffix + 2), NumberStyles.None, CultureInfo.InvariantCulture, out var version)
            ? version
            : throw new InvalidOperationException($"Message name '{messageName}' does not end with '.vN'.");
    }

    // Pnmt.<Module>.Contracts -> <module>@<version>
    public static string GetProducer(Assembly assembly)
    {
        var segments = assembly.GetName().Name!.Split('.');
        var module = segments.Length > 1 ? segments[1] : segments[0];
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
            ?? assembly.GetName().Version!.ToString(3);

        return $"{module.ToLowerInvariant()}@{version}";
    }
}
