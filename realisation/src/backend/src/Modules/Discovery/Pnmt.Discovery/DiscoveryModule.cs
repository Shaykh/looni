using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Pnmt.Discovery;

public static class DiscoveryModule
{
    public const string Name = "discovery";   // schéma PostgreSQL et préfixe producteur

    public static IServiceCollection AddDiscoveryModule(this IServiceCollection services, IConfiguration configuration)
        => services;

    public static IEndpointRouteBuilder MapDiscoveryEndpoints(this IEndpointRouteBuilder app)
        => app;
}
