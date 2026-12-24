using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Pnmt.Catalog;

public static class CatalogModule
{
    public const string Name = "catalog";   // schéma PostgreSQL et préfixe producteur

    public static IServiceCollection AddCatalogModule(this IServiceCollection services, IConfiguration configuration)
        => services;

    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder app)
        => app;
}
