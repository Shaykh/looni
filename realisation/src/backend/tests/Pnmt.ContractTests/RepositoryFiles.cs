namespace Pnmt.ContractTests;

/// <summary>Accès aux documents du dépôt qui font foi.</summary>
internal static class RepositoryFiles
{
    private const string OpenApiPath = "docs/api-reference/openapi.yaml";

    /// <summary>
    /// Racine du dépôt. On cherche le contrat et non un simple dossier <c>docs/</c> :
    /// <c>realisation/docs/</c> serait trouvé en premier.
    /// </summary>
    public static string Root { get; } = FindRoot();

    public static string OpenApi => Path.Combine(Root, OpenApiPath);

    public static string EventCatalogue => Path.Combine(Root, "docs/events/catalogue-evenements.md");

    public static string DesignGuide => Path.Combine(Root, "PNMT-CI-Guide-Conception-Technique.md");

    public static string Coverage => Path.Combine(Root, "realisation/contract-coverage.json");

    private static string FindRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, OpenApiPath)))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException($"{OpenApiPath} not found above the test directory.");
    }
}
