using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Infrastructure.Common.Persistence;
using Pnmt.IntegrationTests.Fixtures;
using Wolverine;
using Wolverine.RabbitMQ;

namespace Pnmt.IntegrationTests.Platform;

/// <summary>
/// <see cref="ApiFixture"/> augmentée du module fictif : contexte, handlers, consommateur de file et routes
/// d'essai, enregistrés à l'identique dans chaque hôte.
/// </summary>
public class LedgerApiFixture(PlatformContainersFixture containers) : ApiFixture(containers)
{
    public const string Queue = "pnmt.test.entry-recorded";

    public DeliveryLog Deliveries { get; } = new();

    protected override async Task MigrateAsync()
    {
        await base.MigrateAsync(); // Pnmt.Api --migrate : modules réels

        var exitCode = await MigrationRunner.RunAsync(LedgerServices(Settings["ConnectionStrings:Pnmt"]!));
        if (exitCode != 0)
        {
            throw new InvalidOperationException("The test context could not be migrated.");
        }
    }

    public static IServiceCollection LedgerServices(string connectionString)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(
            new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
                {
                    ["ConnectionStrings:Pnmt"] = connectionString,
                })
                .Build());
        services.AddModuleDbContext<LedgerDbContext>(LedgerDbContext.Schema);
        return services;
    }

    protected override void ConfigureServices(IServiceCollection services, string host)
    {
        services.AddModuleDbContext<LedgerDbContext>(LedgerDbContext.Schema);
        services.AddSingleton(new HostProbe(host, Deliveries));
        // Assembly de test ajoutée après le balayage des validateurs : enregistrement explicite.
        services.AddSingleton<IValidator<RecordEntry>, RecordEntryValidator>();
        services.ConfigureWolverine(options =>
        {
            options.Discovery.IncludeType(typeof(RecordEntryHandler));
            options.Discovery.IncludeType(typeof(EntryRecordedHandler));
            options.Discovery.IncludeType(typeof(KeepLocalHandler));
            options.ListenToRabbitQueue(Queue, queue => queue.BindExchange(MessagingSetup.EventsExchange, "test.entry-recorded.v1"));
        });

        if (string.Equals(host, "api", StringComparison.Ordinal))
        {
            services.AddSingleton<IStartupFilter, LedgerEndpoints>();
            services.Configure<AuthorizationOptions>(options => options.AddPolicy(
                LedgerEndpoints.MfaPolicy, policy => policy.RequireAuthenticatedUser().AddRequirements(new SecondFactorRequirement())));
            services.AddSingleton<IAuthorizationHandler, SecondFactorHandler>();
        }
    }
}
