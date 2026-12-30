using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Pnmt.Infrastructure.Common.Messaging;
using Wolverine.EntityFrameworkCore;

namespace Pnmt.Infrastructure.Common.Persistence;

public static class ModuleDbContextSetup
{
    public const string MigrationsHistoryTable = "__ef_migrations";

    /// <summary>
    /// Enregistre le <c>DbContext</c> d'un module : Outbox Wolverine dans la même transaction, noms SQL en
    /// <c>snake_case</c>, historique des migrations dans le schéma du module (Guide A5, DAT §7).
    /// </summary>
    /// <param name="schema">Schéma PostgreSQL du module (<c>XxxModule.Name</c>).</param>
    public static IServiceCollection AddModuleDbContext<TContext>(this IServiceCollection services, string schema)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(schema);

        services.AddDbContextWithWolverineIntegration<TContext>(
            (provider, options) =>
            {
                var connectionString = provider.GetRequiredService<IConfiguration>()
                    .GetConnectionString(MessagingSetup.DatabaseConnectionName);
                options
                    .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable(MigrationsHistoryTable, schema))
                    .UseSnakeCaseNamingConvention();
            },
            MessagingSetup.StorageSchema);

        return services.AddSingleton(new ModuleDbContextRegistration(schema, typeof(TContext)));
    }
}
