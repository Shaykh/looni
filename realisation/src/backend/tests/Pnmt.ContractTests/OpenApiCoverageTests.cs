using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;
using Pnmt.Infrastructure.Common.Security;
using Shouldly;

namespace Pnmt.ContractTests;

public sealed class OpenApiCoverageTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly ContractOperation Managed = new("getThing", "GET", "/api/v1/things/{x}", "POL-001", false);
    private static readonly ContractOperation Public = new("listThings", "GET", "/api/public/v1/things", "POL-030", true);

    private IReadOnlyList<Endpoint> Endpoints => factory.Services.GetRequiredService<EndpointDataSource>().Endpoints;

    [Fact]
    public async Task Exposed_endpoints_match_the_contract()
    {
        var contract = await OpenApiContract.LoadAsync(TestContext.Current.CancellationToken);

        // Garde : la source d'endpoints de l'hôte est bien lue.
        Endpoints.OfType<RouteEndpoint>().Select(endpoint => endpoint.RoutePattern.RawText).ShouldContain("/health/live", StringComparer.Ordinal);

        var gaps = ContractCoverage.EndpointGaps(contract, Endpoints);

        gaps.ShouldBeEmpty(string.Join(Environment.NewLine, gaps));
    }

    [Fact]
    public void Operations_due_at_the_current_iteration_are_implemented()
    {
        var gaps = ContractCoverage.MissingOperations(CoveragePlan.Load(), Endpoints);

        gaps.ShouldBeEmpty(string.Join(Environment.NewLine, gaps));
    }

    [Fact]
    public async Task Coverage_file_lists_exactly_the_contract_operations()
    {
        var contract = await OpenApiContract.LoadAsync(TestContext.Current.CancellationToken);
        var plan = CoveragePlan.Load();
        var operations = contract.Select(operation => operation.OperationId).ToArray();

        var missing = operations.Except(plan.Operations.Keys, StringComparer.Ordinal).ToArray();
        var unknown = plan.Operations.Keys.Except(operations, StringComparer.Ordinal).ToArray();

        missing.ShouldBeEmpty($"Missing in contract-coverage.json: {string.Join(", ", missing)}");
        unknown.ShouldBeEmpty($"Unknown in contract-coverage.json: {string.Join(", ", unknown)}");
        foreach (var exception in plan.Exceptions)
        {
            operations.ShouldContain(exception.OperationId, StringComparer.Ordinal);
            exception.Reason.ShouldNotBeNullOrWhiteSpace(exception.OperationId);
        }
    }

    [Fact]
    public async Task Contract_is_read_with_policies_and_anonymity()
    {
        var contract = await OpenApiContract.LoadAsync(TestContext.Current.CancellationToken);

        contract.Count.ShouldBeGreaterThanOrEqualTo(91);
        contract.Single(operation => string.Equals(operation.OperationId, "searchDocuments", StringComparison.Ordinal))
            .ShouldBe(new ContractOperation("searchDocuments", "GET", "/api/public/v1/search", "POL-030", true, "200,400"));
        contract.Single(operation => string.Equals(operation.OperationId, "createInstitution", StringComparison.Ordinal)).IsAnonymous.ShouldBeFalse();
    }

    [Fact]
    public void Conforming_endpoints_produce_no_gap()
    {
        var endpoints = new[]
        {
            Fake("GET", "/api/v1/things/{id:guid}", "getThing", new AuthorizeAttribute("POL-001")),
            Fake("GET", "/api/public/v1/things/", "listThings", new AllowAnonymousAttribute(), new PublicPolicyMetadata("POL-030")),
            Fake("GET", "/health/live", name: null, new AllowAnonymousAttribute()),
        };

        ContractCoverage.EndpointGaps([Managed, Public], endpoints).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("GET", "/api/v1/things/{id}", "unknownThing", "POL-001", "is not an operationId")]
    [InlineData("GET", "/api/v1/things/{id}", null, "POL-001", "is not an operationId")]
    [InlineData("POST", "/api/v1/things/{id}", "getThing", "POL-001", "contract says GET")]
    [InlineData("GET", "/api/v1/other/{id}", "getThing", "POL-001", "contract says GET /api/v1/things/{x}")]
    [InlineData("GET", "/api/v1/things/{id}", "getThing", "POL-002", "requires policy POL-001")]
    [InlineData("GET", "/api/v1/things/{id}", "getThing", null, "requires policy POL-001")]
    public void Non_conforming_endpoint_is_detected(string method, string route, string? name, string? policy, string expected)
    {
        object authorization = policy is null ? new AllowAnonymousAttribute() : new AuthorizeAttribute(policy);

        var gaps = ContractCoverage.EndpointGaps([Managed], [Fake(method, route, name, authorization)]);

        gaps.ShouldHaveSingleItem().ShouldContain(expected);
    }

    [Theory]
    [InlineData(false, "POL-030")]
    [InlineData(true, null)]
    [InlineData(true, "POL-031")]
    public void Anonymous_operation_without_its_public_policy_is_detected(bool allowAnonymous, string? publicPolicy)
    {
        var metadata = new List<object> { new AuthorizeAttribute("POL-030") };
        if (allowAnonymous)
        {
            metadata.Add(new AllowAnonymousAttribute());
        }

        if (publicPolicy is not null)
        {
            metadata.Add(new PublicPolicyMetadata(publicPolicy));
        }

        var gaps = ContractCoverage.EndpointGaps([Public], [Fake("GET", Public.Route, "listThings", [.. metadata])]);

        gaps.ShouldHaveSingleItem().ShouldContain("anonymous operation requires");
    }

    [Theory]
    [InlineData(new[] { 200, 403, 404 })]
    [InlineData(new[] { 404, 200, 403, 401, 500 })]
    public void Endpoint_declaring_the_contract_responses_produces_no_gap(int[] declared)
    {
        var operation = Managed with { Responses = "200,403,404" };

        var gaps = ContractCoverage.EndpointGaps([operation], [FakeWithResponses(declared)]);

        gaps.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(new[] { 200, 403 }, "declares responses '200,403'")]
    [InlineData(new[] { 200, 403, 404, 409 }, "declares responses '200,403,404,409'")]
    [InlineData(new int[0], "declares responses ''")]
    public void Missing_or_extra_response_code_is_detected(int[] declared, string expected)
    {
        var operation = Managed with { Responses = "200,403,404" };

        var gaps = ContractCoverage.EndpointGaps([operation], [FakeWithResponses(declared)]);

        gaps.ShouldHaveSingleItem().ShouldContain(expected);
    }

    private static RouteEndpoint FakeWithResponses(int[] statusCodes) => Fake(
        "GET",
        "/api/v1/things/{id}",
        "getThing",
        [new AuthorizeAttribute("POL-001"), .. statusCodes.Select(code => new ProducesResponseTypeMetadata(code))]);

    [Fact]
    public void Operation_due_but_not_implemented_is_detected()
    {
        var plan = new CoveragePlan(
            CurrentIteration: 2,
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["getThing"] = 1,
                ["overdueThing"] = 1,
                ["dueThing"] = 2,
                ["exceptedThing"] = 2,
                ["laterThing"] = 3,
            },
            [new CoverageException("exceptedThing", "test")]);

        var gaps = ContractCoverage.MissingOperations(
            plan, [Fake("GET", "/api/v1/things/{id}", "getThing", new AuthorizeAttribute("POL-001"))]);

        gaps.ShouldBe(
            ["overdueThing (iteration 1) is not implemented", "dueThing (iteration 2) is not implemented"],
            ignoreOrder: true);
    }

    private static RouteEndpoint Fake(string method, string route, string? name, params object[] metadata)
    {
        var items = new List<object>(metadata) { new HttpMethodMetadata([method]) };
        if (name is not null)
        {
            items.Add(new EndpointNameMetadata(name));
        }

        return new RouteEndpoint(
            _ => Task.CompletedTask, RoutePatternFactory.Parse(route), 0, new EndpointMetadataCollection(items), name);
    }
}
