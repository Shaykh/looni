namespace Pnmt.Workers;

/// <summary>Profils d'exécution des workers, lus depuis <c>WORKER_PROFILE</c> (liste séparée par des virgules).</summary>
public static class WorkerProfiles
{
    public const string EnvironmentVariable = "WORKER_PROFILE";

    public static IReadOnlyList<string> Known { get; } = ["ingestion", "ocr", "indexing", "background", "ai-extraction"];

    public static string[] Parse(string? value)
    {
        var profiles = (value ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var unknown = profiles.Where(profile => !Known.Contains(profile, StringComparer.Ordinal)).ToArray();

        if (profiles.Length == 0 || unknown.Length > 0)
        {
            var problem = profiles.Length == 0 ? "is not set" : $"contains unknown profile(s): {string.Join(", ", unknown)}";
            throw new InvalidOperationException(
                $"{EnvironmentVariable} {problem}. Allowed values (comma separated): {string.Join(", ", Known)}.");
        }

        return profiles;
    }
}
