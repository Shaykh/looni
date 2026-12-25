using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Pnmt.Infrastructure.Common.Persistence;

/// <summary>
/// Applique les migrations des modules (<c>Pnmt.Api --migrate</c>, DAT §7). Aucun hôte n'est démarré : ni serveur
/// HTTP, ni Wolverine, ni RabbitMQ.
/// </summary>
public static partial class MigrationRunner
{
    public const string Argument = "--migrate";

    // Ordre imposé ; les autres schémas suivent, par ordre alphabétique.
    private static readonly string[] SchemaOrder = ["organization", "access", "audit", "notification"];

    /// <summary>Ordre d'application, indépendant de l'ordre des inscriptions.</summary>
    public static IReadOnlyList<ModuleDbContextRegistration> Sort(IEnumerable<ModuleDbContextRegistration> registrations) =>
        [.. registrations
            .OrderBy(registration =>
            {
                var rank = Array.IndexOf(SchemaOrder, registration.Schema);
                return rank < 0 ? SchemaOrder.Length : rank;
            })
            .ThenBy(registration => registration.Schema, StringComparer.Ordinal)];

    /// <returns>Code de sortie du processus : 0 si toutes les migrations sont appliquées, 1 sinon.</returns>
    public static async Task<int> RunAsync(IServiceCollection services, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(services);

        var provider = services.BuildServiceProvider();
        await using (provider.ConfigureAwait(false))
        {
            var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(MigrationRunner).FullName!);
            try
            {
                var registrations = Sort(provider.GetServices<ModuleDbContextRegistration>());
                foreach (var registration in registrations)
                {
                    var scope = provider.CreateAsyncScope();
                    await using (scope.ConfigureAwait(false))
                    {
                        var context = (DbContext)scope.ServiceProvider.GetRequiredService(registration.ContextType);
                        LogMigrating(logger, registration.Schema);
                        await context.Database.MigrateAsync(ct).ConfigureAwait(false);
                    }
                }

                LogCompleted(logger, registrations.Count);
                return 0;
            }
            catch (Exception exception)
            {
                LogFailed(logger, exception);
                return 1;
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Applying migrations of schema {Schema}")]
    private static partial void LogMigrating(ILogger logger, string schema);

    [LoggerMessage(Level = LogLevel.Information, Message = "Migrations completed ({Count} module context(s))")]
    private static partial void LogCompleted(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Critical, Message = "Migration failed")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
