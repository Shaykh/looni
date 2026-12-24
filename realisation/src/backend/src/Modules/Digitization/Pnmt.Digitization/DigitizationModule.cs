using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Pnmt.Digitization;

public static class DigitizationModule
{
    public const string Name = "digitization";   // schéma PostgreSQL et préfixe producteur

    public static IServiceCollection AddDigitizationModule(this IServiceCollection services, IConfiguration configuration)
        => services;

    public static IEndpointRouteBuilder MapDigitizationEndpoints(this IEndpointRouteBuilder app)
        => app;
}
