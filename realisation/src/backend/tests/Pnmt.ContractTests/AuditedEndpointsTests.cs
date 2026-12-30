using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Pnmt.Infrastructure.Common.Auditing;
using Shouldly;

namespace Pnmt.ContractTests;

/// <summary>
/// Critère 6 de l'itération 01 : un refus est tracé. Tout endpoint d'écriture du back-office déclare son action
/// d'audit, sans laquelle le 403 de sa politique ne laisserait aucune trace.
/// </summary>
public sealed class AuditedEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string BackOffice = "/api/backoffice/";

    [Fact]
    public void Every_back_office_write_endpoint_declares_its_audit_action()
    {
        var writes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => ("/" + endpoint.RoutePattern.RawText?.TrimStart('/'))
                .StartsWith(BackOffice, StringComparison.OrdinalIgnoreCase))
            .Where(endpoint => endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods
                .Any(method => !HttpMethods.IsGet(method) && !HttpMethods.IsHead(method)) ?? true)
            .ToArray();

        writes.ShouldNotBeEmpty();
        writes.Where(endpoint => endpoint.Metadata.GetMetadata<AuditedEndpointMetadata>() is null)
            .Select(endpoint => endpoint.DisplayName)
            .ShouldBeEmpty("Add .Audits<TCommand>() to these endpoints.");
    }
}
