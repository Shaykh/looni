using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Pnmt.Reporting;

public static class ReportingModule
{
    public const string Name = "reporting";   // schéma PostgreSQL et préfixe producteur

    public static IServiceCollection AddReportingModule(this IServiceCollection services, IConfiguration configuration)
        => services;

    public static IEndpointRouteBuilder MapReportingEndpoints(this IEndpointRouteBuilder app)
        => app;
}
