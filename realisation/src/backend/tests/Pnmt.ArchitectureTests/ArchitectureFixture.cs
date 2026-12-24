using System.Reflection;
using System.Xml.Linq;
using ArchUnitNET.Loader;
using Architecture = ArchUnitNET.Domain.Architecture;

namespace Pnmt.ArchitectureTests;

/// <summary>Assemblies et projets PNMT analysés par les tests d'architecture.</summary>
internal static class ArchitectureFixture
{
    public static IReadOnlyList<string> Modules { get; } =
    [
        "Access", "Audit", "Catalog", "Digitization", "Discovery", "Ingestion",
        "Notification", "Organization", "Preservation", "Reporting", "Rights", "Workflow",
    ];

    /// <summary>Assemblies des hôtes et de tout ce qu'ils référencent (copiées à côté des tests).</summary>
    public static IReadOnlyDictionary<string, Assembly> Assemblies { get; } = Directory
        .EnumerateFiles(AppContext.BaseDirectory, "Pnmt.*.dll")
        .Select(path => Path.GetFileNameWithoutExtension(path))
        .Where(name => !name.EndsWith("Tests", StringComparison.Ordinal))
        .ToDictionary(name => name, name => Assembly.Load(new AssemblyName(name)), StringComparer.Ordinal);

    public static Architecture Architecture { get; } =
        new ArchLoader().LoadAssemblies([.. Assemblies.Values]).Build();

    private static string BackendRoot { get; } = FindBackendRoot();

    public static Assembly Module(string module) => Assemblies[$"Pnmt.{module}"];

    public static Assembly Contracts(string module) => Assemblies[$"Pnmt.{module}.Contracts"];

    /// <summary>
    /// Références déclarées par un projet (nom des projets, paquets et frameworks). Complète l'analyse des
    /// types : une référence inutilisée n'apparaît pas dans l'assembly compilée.
    /// </summary>
    public static (string[] Projects, string[] Others) References(string projectName)
    {
        var file = Directory
            .EnumerateFiles(Path.Combine(BackendRoot, "src"), $"{projectName}.csproj", SearchOption.AllDirectories)
            .Single();
        var items = XDocument.Load(file).Descendants().ToArray();

        var projects = items
            .Where(item => string.Equals(item.Name.LocalName, "ProjectReference", StringComparison.Ordinal))
            .Select(item => Path.GetFileNameWithoutExtension(item.Attribute("Include")!.Value.Replace('\\', '/')))
            .ToArray();
        var others = items
            .Where(item => item.Name.LocalName is "PackageReference" or "FrameworkReference" or "Reference")
            .Select(item => item.Attribute("Include")!.Value)
            .ToArray();

        return (projects, others);
    }

    private static string FindBackendRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Pnmt.sln")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("Pnmt.sln not found above the test directory.");
    }
}
