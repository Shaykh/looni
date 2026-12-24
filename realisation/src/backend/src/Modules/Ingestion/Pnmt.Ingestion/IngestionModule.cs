using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Pnmt.Ingestion;

public static class IngestionModule
{
    public const string Name = "ingestion";   // schéma PostgreSQL et préfixe producteur

    public static IServiceCollection AddIngestionModule(this IServiceCollection services, IConfiguration configuration)
        => services;

    public static IEndpointRouteBuilder MapIngestionEndpoints(this IEndpointRouteBuilder app)
        => app;
}
