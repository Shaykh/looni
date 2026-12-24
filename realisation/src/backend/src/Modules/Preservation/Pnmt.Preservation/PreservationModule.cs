using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Pnmt.Preservation;

public static class PreservationModule
{
    public const string Name = "preservation";   // schéma PostgreSQL et préfixe producteur

    public static IServiceCollection AddPreservationModule(this IServiceCollection services, IConfiguration configuration)
        => services;

    public static IEndpointRouteBuilder MapPreservationEndpoints(this IEndpointRouteBuilder app)
        => app;
}
