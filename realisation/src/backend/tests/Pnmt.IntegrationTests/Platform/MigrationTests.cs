using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pnmt.Infrastructure.Common.Persistence;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

namespace Pnmt.IntegrationTests.Platform;

[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class MigrationTests(PlatformContainersFixture containers)
{
    [Fact]
    public async Task Api_migrate_exits_without_broker_and_without_creating_the_wolverine_schema()
    {
        var settings = await containers.CreateIsolatedSettingsAsync();
        var connectionString = settings["ConnectionStrings:Pnmt"]!;

        // Aucune configuration RabbitMQ ni S3 : un hôte démarré échouerait, et un serveur HTTP ne rendrait pas la main.
        var (exitCode, output) = await ApiProcess.MigrateAsync(connectionString, TestContext.Current.CancellationToken);

        exitCode.ShouldBe(0, output);
        output.ShouldContain("Migrations completed");
        output.ShouldNotContain("Now listening on");
        (await CountAsync(connectionString, "SELECT count(*) FROM information_schema.schemata WHERE schema_name = 'wolverine'"))
            .ShouldBe(0);
    }

    [Fact]
    public async Task Module_context_is_migrated_in_its_schema_with_snake_case_names_and_only_once()
    {
        var settings = await containers.CreateIsolatedSettingsAsync();
        var connectionString = settings["ConnectionStrings:Pnmt"]!;

        (await MigrationRunner.RunAsync(LedgerApiFixture.LedgerServices(connectionString), TestContext.Current.CancellationToken))
            .ShouldBe(0);
        (await MigrationRunner.RunAsync(LedgerApiFixture.LedgerServices(connectionString), TestContext.Current.CancellationToken))
            .ShouldBe(0);

        (await CountAsync(connectionString, "SELECT count(*) FROM testledger.__ef_migrations")).ShouldBe(1);
        (await CountAsync(connectionString, "SELECT count(owner_label) + 1 FROM testledger.ledger_entry")).ShouldBe(1);
        // Les tables d'Outbox appartiennent à Wolverine, pas aux migrations des modules.
        (await CountAsync(connectionString, "SELECT count(*) FROM information_schema.schemata WHERE schema_name = 'wolverine'"))
            .ShouldBe(0);
    }

    private static async Task<long> CountAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        return (long)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }
}
