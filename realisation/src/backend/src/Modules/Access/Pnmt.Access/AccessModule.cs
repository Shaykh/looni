using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Pnmt.Access;

public static class AccessModule
{
    public const string Name = "access";   // schéma PostgreSQL et préfixe producteur

    public static IServiceCollection AddAccessModule(this IServiceCollection services, IConfiguration configuration)
        => services;

    public static IEndpointRouteBuilder MapAccessEndpoints(this IEndpointRouteBuilder app)
        => app;
}
