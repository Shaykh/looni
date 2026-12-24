using System.Text.Json;

namespace Pnmt.ContractTests;

/// <summary>Contenu de <c>realisation/contract-coverage.json</c> (décision D3).</summary>
internal sealed record CoveragePlan(
    int CurrentIteration,
    Dictionary<string, int> Operations,
    IReadOnlyList<CoverageException> Exceptions)
{
    public static CoveragePlan Load() =>
        JsonSerializer.Deserialize<CoveragePlan>(File.ReadAllText(RepositoryFiles.Coverage), JsonSerializerOptions.Web)!;
}
