using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Pnmt.Organization;

public static class OrganizationModule
{
    public const string Name = "organization";   // schéma PostgreSQL et préfixe producteur

    public static IServiceCollection AddOrganizationModule(this IServiceCollection services, IConfiguration configuration)
        => services;

    public static IEndpointRouteBuilder MapOrganizationEndpoints(this IEndpointRouteBuilder app)
        => app;
}
