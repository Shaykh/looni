using System.Globalization;
using Microsoft.OpenApi;
using Microsoft.OpenApi.Reader;

namespace Pnmt.ContractTests;

/// <summary>Opérations de <c>docs/api-reference/openapi.yaml</c>.</summary>
internal static class OpenApiContract
{
    public static async Task<IReadOnlyList<ContractOperation>> LoadAsync(CancellationToken cancellationToken)
    {
        var settings = new OpenApiReaderSettings();
        settings.AddYamlReader();
        var (document, diagnostic) = await OpenApiDocument.LoadAsync(RepositoryFiles.OpenApi, settings, cancellationToken);

        if (document is null || diagnostic is { Errors.Count: > 0 })
        {
            throw new InvalidOperationException(
                $"Invalid OpenAPI contract: {string.Join("; ", diagnostic?.Errors.Select(error => error.ToString()) ?? [])}");
        }

        return
        [
            .. from path in document.Paths
               from operation in path.Value.Operations!
               select new ContractOperation(
                   operation.Value.OperationId!,
                   operation.Key.Method,
                   ContractCoverage.NormalizeRoute(path.Key),
                   ReadPolicy(operation.Value),
                   IsAnonymous(operation.Value),
                   ContractCoverage.ResponseList(operation.Value.Responses!.Keys
                       .Select(code => int.Parse(code, NumberStyles.None, CultureInfo.InvariantCulture)))),
        ];
    }

    private static string ReadPolicy(OpenApiOperation operation) =>
        operation.Extensions is not null
        && operation.Extensions.TryGetValue("x-policy", out var extension)
        && extension is JsonNodeExtension { Node: { } node }
            ? node.GetValue<string>()
            : throw new InvalidOperationException($"{operation.OperationId}: x-policy is missing in the contract.");

    // Anonyme : `security: []` ou une exigence vide `{}` (accès anonyme ou authentifié).
    private static bool IsAnonymous(OpenApiOperation operation) =>
        operation.Security is { } security && (security.Count == 0 || security.Any(requirement => requirement.Count == 0));
}
