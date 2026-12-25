using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Pnmt.Audit.Application;
using Pnmt.Audit.Infrastructure;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Persistence;
using Wolverine;

namespace Pnmt.Audit;

public static class AuditModule
{
    public const string Name = "audit";   // schéma PostgreSQL et préfixe producteur

    public static IServiceCollection AddAuditModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<AuditDbContext>(Name);
        // Inscriptions par type : ServiceLocationPolicy vaut NotAllowed.
        services.AddScoped<IAuditEntryStore, AuditEntryStore>();
        services.AddHttpContextAccessor();
        services.ConfigureWolverine(options => options.UsePnmtAudit());
        return services;
    }

    public static IEndpointRouteBuilder MapAuditEndpoints(this IEndpointRouteBuilder app)
        => app;
}
