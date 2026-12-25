using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Pnmt.Infrastructure.Common.Security;

namespace Pnmt.ContractTests;

/// <summary>Comparaison entre le contrat, les endpoints exposés et le plan de couverture.</summary>
internal static partial class ContractCoverage
{
    private const string ApiPrefix = "/api/";

    public static string NormalizeRoute(string route) => RouteParameter().Replace("/" + route.Trim('/'), "{x}");

    // 401 : ajouté par l'authentification ; 500 : par le gestionnaire global (Guide A6).
    private static readonly int[] ImplicitResponses = [401, 500];

    /// <summary>Liste comparable de codes de réponse, sans les codes implicites.</summary>
    public static string ResponseList(IEnumerable<int> statusCodes) => string.Join(',', statusCodes
        .Except(ImplicitResponses)
        .Order()
        .Select(code => code.ToString(CultureInfo.InvariantCulture)));

    /// <summary>
    /// Règles 1 et 2 : chaque endpoint sous <c>/api/</c> respecte son opération, codes de réponse compris.
    /// </summary>
    public static IReadOnlyList<string> EndpointGaps(
        IReadOnlyCollection<ContractOperation> contract, IEnumerable<Endpoint> endpoints)
    {
        var operations = contract.ToDictionary(operation => operation.OperationId, StringComparer.Ordinal);
        var gaps = new List<string>();

        foreach (var (endpoint, route) in ApiEndpoints(endpoints))
        {
            var methods = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [];
            var label = $"{string.Join(',', methods)} {route}";
            var name = Name(endpoint);

            if (name is null || !operations.TryGetValue(name, out var operation))
            {
                gaps.Add($"{label}: name '{name}' is not an operationId of the contract");
                continue;
            }

            if (methods is not [var method] || !string.Equals(method, operation.Method, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(route, operation.Route, StringComparison.Ordinal))
            {
                gaps.Add($"{name}: exposed as {label}, contract says {operation.Method} {operation.Route}");
            }

            gaps.AddRange(PolicyGaps(endpoint, operation));

            var declared = ResponseList(endpoint.Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>()
                .Select(metadata => metadata.StatusCode)
                .Distinct());
            if (!string.Equals(declared, operation.Responses, StringComparison.Ordinal))
            {
                gaps.Add($"{name}: declares responses '{declared}', contract says '{operation.Responses}' (401 and 500 excepted)");
            }
        }

        return gaps;
    }

    /// <summary>Règle 3 : toute opération due à l'itération courante est implémentée.</summary>
    public static IReadOnlyList<string> MissingOperations(CoveragePlan plan, IEnumerable<Endpoint> endpoints)
    {
        var implemented = ApiEndpoints(endpoints).Select(item => Name(item.Endpoint)).ToHashSet(StringComparer.Ordinal);
        var excepted = plan.Exceptions.Select(exception => exception.OperationId).ToHashSet(StringComparer.Ordinal);

        return
        [
            .. plan.Operations
                .Where(operation => operation.Value <= plan.CurrentIteration
                    && !implemented.Contains(operation.Key)
                    && !excepted.Contains(operation.Key))
                .Select(operation => $"{operation.Key} (iteration {operation.Value}) is not implemented"),
        ];
    }

    private static IEnumerable<(RouteEndpoint Endpoint, string Route)> ApiEndpoints(IEnumerable<Endpoint> endpoints) =>
        endpoints.OfType<RouteEndpoint>()
            .Select(endpoint => (endpoint, NormalizeRoute(endpoint.RoutePattern.RawText ?? string.Empty)))
            .Where(item => item.Item2.StartsWith(ApiPrefix, StringComparison.OrdinalIgnoreCase));

    private static string? Name(Endpoint endpoint) => endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName;

    private static IEnumerable<string> PolicyGaps(Endpoint endpoint, ContractOperation operation)
    {
        var allowsAnonymous = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;

        if (operation.IsAnonymous)
        {
            var publicPolicy = endpoint.Metadata.GetMetadata<PublicPolicyMetadata>()?.Policy;
            if (!allowsAnonymous || !string.Equals(publicPolicy, operation.Policy, StringComparison.Ordinal))
            {
                yield return $"{operation.OperationId}: anonymous operation requires AllowAnonymous and public policy "
                    + $"{operation.Policy} (anonymous: {allowsAnonymous}, public policy: '{publicPolicy}')";
            }

            yield break;
        }

        var policies = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()
            .Select(data => data.Policy)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (allowsAnonymous || policies is not [var policy] || !string.Equals(policy, operation.Policy, StringComparison.Ordinal))
        {
            yield return $"{operation.OperationId}: requires policy {operation.Policy} "
                + $"(anonymous: {allowsAnonymous}, policies: '{string.Join(',', policies)}')";
        }
    }

    [GeneratedRegex(@"\{[^}]*\}", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RouteParameter();
}
