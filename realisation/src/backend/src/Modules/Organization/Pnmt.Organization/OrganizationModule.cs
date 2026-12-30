using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Pnmt.Infrastructure.Common.Persistence;
using Pnmt.Organization.Application.Disciplines;
using Pnmt.Organization.Application.Settings;
using Pnmt.Organization.Application.Units;
using Pnmt.Organization.Contracts;
using Pnmt.Organization.Endpoints;
using Pnmt.Organization.Infrastructure;

namespace Pnmt.Organization;

public static class OrganizationModule
{
    public const string Name = "organization";   // schéma PostgreSQL et préfixe producteur

    public static IServiceCollection AddOrganizationModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<OrganizationDbContext>(Name);
        // Enregistrements par type : Wolverine ne résout pas de fabrique dans un handler.
        services.AddScoped<IUnitTree, UnitTree>();
        services.AddScoped<IDisciplineHierarchy, DisciplineHierarchy>();
        services.AddScoped<IUnitStore, UnitStore>();
        services.AddScoped<IInstitutionSettingsStore, InstitutionSettingsStore>();
        services.AddScoped<IDisciplineStore, DisciplineStore>();
        // Singleton sans état : un handler d'un autre module le reçoit sans que son DbContext lui devienne visible.
        services.AddSingleton<IOrganizationModule, OrganizationModuleFacade>();
        return services;
    }

    public static IEndpointRouteBuilder MapOrganizationEndpoints(this IEndpointRouteBuilder app)
    {
        OrganizationUnitEndpoints.Map(app);
        InstitutionSettingsEndpoints.Map(app);
        DisciplineEndpoints.Map(app);
        return app;
    }
}
