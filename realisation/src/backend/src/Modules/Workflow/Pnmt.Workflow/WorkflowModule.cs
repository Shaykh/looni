using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Pnmt.Workflow;

public static class WorkflowModule
{
    public const string Name = "workflow";   // schéma PostgreSQL et préfixe producteur

    public static IServiceCollection AddWorkflowModule(this IServiceCollection services, IConfiguration configuration)
        => services;

    public static IEndpointRouteBuilder MapWorkflowEndpoints(this IEndpointRouteBuilder app)
        => app;
}
