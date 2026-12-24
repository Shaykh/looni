using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Pnmt.Rights;

public static class RightsModule
{
    public const string Name = "rights";   // schéma PostgreSQL et préfixe producteur

    public static IServiceCollection AddRightsModule(this IServiceCollection services, IConfiguration configuration)
        => services;

    public static IEndpointRouteBuilder MapRightsEndpoints(this IEndpointRouteBuilder app)
        => app;
}
