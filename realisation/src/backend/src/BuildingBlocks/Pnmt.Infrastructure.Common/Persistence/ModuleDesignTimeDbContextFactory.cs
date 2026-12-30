using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Pnmt.Infrastructure.Common.Messaging;

namespace Pnmt.Infrastructure.Common.Persistence;

/// <summary>
/// Fabrique de <c>dotnet ef</c> : même configuration qu'à l'exécution, sans hôte, sans base ni secret. Chaque
/// module en dérive une classe publique à côté de son <c>DbContext</c>. La chaîne de connexion est factice :
/// elle suffit à créer une migration et à produire son script, pas à l'appliquer (voir <c>--migrate</c>).
/// </summary>
public abstract class ModuleDesignTimeDbContextFactory<TContext>(string schema) : IDesignTimeDbContextFactory<TContext>
    where TContext : DbContext
{
    private const string UnusedConnectionString = "Host=design-time.invalid;Database=pnmt";

    public TContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                [$"ConnectionStrings:{MessagingSetup.DatabaseConnectionName}"] = UnusedConnectionString,
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddModuleDbContext<TContext>(schema);

        // Le fournisseur vit aussi longtemps que le processus de l'outil, comme le contexte qu'il construit.
        return services.BuildServiceProvider().CreateScope().ServiceProvider.GetRequiredService<TContext>();
    }
}
