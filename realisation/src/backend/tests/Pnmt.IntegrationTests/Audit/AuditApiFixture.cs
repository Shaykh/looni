using FluentValidation;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Infrastructure.Common.Persistence;
using Pnmt.IntegrationTests.Fixtures;
using Pnmt.IntegrationTests.Platform;
using Wolverine;
using Wolverine.RabbitMQ;

namespace Pnmt.IntegrationTests.Audit;

/// <summary>API réelle, module fictif de <see cref="LedgerDbContext"/> et commandes auditées d'essai.</summary>
public sealed class AuditApiFixture(PlatformContainersFixture containers) : ApiFixture(containers)
{
    /// <summary>File liée à l'événement d'essai, que l'API n'écoute pas : sa profondeur compte les publications.</summary>
    public const string EventQueue = "pnmt.test.audited-events";

    protected override async Task MigrateAsync()
    {
        await base.MigrateAsync(); // Pnmt.Api --migrate : le schéma audit en fait partie

        var connectionString = Settings["ConnectionStrings:Pnmt"]!;
        if (await MigrationRunner.RunAsync(LedgerApiFixture.LedgerServices(connectionString)) != 0)
        {
            throw new InvalidOperationException("The test context could not be migrated.");
        }

        // Échec à la validation de la transaction, après l'enregistrement des changements.
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            $"""
            CREATE FUNCTION testledger.reject_marked() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF NEW.code = '{AuditedRecord.RejectedAtCommit}' THEN RAISE EXCEPTION 'rejected at commit'; END IF;
                RETURN NULL;
            END
            $$;
            CREATE CONSTRAINT TRIGGER tr_reject_marked AFTER INSERT ON testledger.ledger_entry
                DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION testledger.reject_marked();
            """,
            connection);
        await command.ExecuteNonQueryAsync();
    }

    protected override void ConfigureServices(IServiceCollection services, string host)
    {
        services.AddModuleDbContext<LedgerDbContext>(LedgerDbContext.Schema);
        services.AddSingleton<IValidator<AuditedRecord>, AuditedRecordValidator>();
        services.ConfigureWolverine(options =>
        {
            options.Discovery.IncludeType(typeof(AuditedRecordHandler));
            options.Discovery.IncludeType(typeof(AuditedPingHandler));
            options.Discovery.IncludeType(typeof(AuditedNotifyHandler));
            options.ListenToRabbitQueue(EventQueue, queue => queue.BindExchange(MessagingSetup.EventsExchange, "test.entry-recorded.v1"));
        });
        services.AddSingleton<IStartupFilter, AuditEndpoints>();
    }
}
