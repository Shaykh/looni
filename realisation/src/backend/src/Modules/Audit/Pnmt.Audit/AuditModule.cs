using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Pnmt.Audit;

public static class AuditModule
{
    public const string Name = "audit";   // schéma PostgreSQL et préfixe producteur

    public static IServiceCollection AddAuditModule(this IServiceCollection services, IConfiguration configuration)
        => services;

    public static IEndpointRouteBuilder MapAuditEndpoints(this IEndpointRouteBuilder app)
        => app;
}
