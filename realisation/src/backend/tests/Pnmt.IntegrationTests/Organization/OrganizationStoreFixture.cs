using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pnmt.Infrastructure.Common.Persistence;
using Pnmt.IntegrationTests.Fixtures;
using Pnmt.IntegrationTests.Platform;
using Pnmt.Organization.Application.Units;
using Pnmt.Organization.Domain.Units;
using Pnmt.Organization.Infrastructure;
using Pnmt.SharedKernel;
using Shouldly;
using Wolverine;

namespace Pnmt.IntegrationTests.Organization;

/// <summary>
/// <see cref="ApiFixture"/> pour la persistance du référentiel : handlers d'essai et, comme dans un autre module,
/// un second <c>DbContext</c>.
/// </summary>
public sealed class OrganizationStoreFixture(PlatformContainersFixture containers) : ApiFixture(containers)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Transaction validée à la fin, comme celle d'un handler transactionnel.</summary>
    public async Task<T> InTransactionAsync<T>(Func<IUnitTree, OrganizationDbContext, Task<T>> work)
    {
        ArgumentNullException.ThrowIfNull(work);

        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrganizationDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(Ct);
        var result = await work(scope.ServiceProvider.GetRequiredService<IUnitTree>(), db);
        await db.SaveChangesAsync(Ct);
        await transaction.CommitAsync(Ct);
        return result;
    }

    public async Task<T> QueryAsync<T>(Func<OrganizationDbContext, Task<T>> query)
    {
        ArgumentNullException.ThrowIfNull(query);

        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<OrganizationDbContext>());
    }

    public async Task<OrganizationUnit> InstitutionAsync(string? name = null, UnitType type = UnitType.University)
    {
        var unique = name ?? Unique("Établissement");
        var result = await InTransactionAsync((tree, _) => tree.CreateInstitutionAsync(
            new NewInstitution(type, unique, Unique("S"), Sector.Public), Ct));
        return result.Value;
    }

    public async Task<OrganizationUnit> ChildAsync(OrganizationUnit parent, UnitType type, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(parent);

        var result = await InTransactionAsync((tree, _) =>
            tree.CreateChildAsync(parent.Id, new NewUnit(type, name ?? Unique("Unité")), Ct));
        return result.Value;
    }

    public Task<Result<UnitChangeSet>> UpdateAsync(Guid unitId, UnitUpdate update) =>
        InTransactionAsync((tree, _) => tree.UpdateAsync(unitId, update, Guid.CreateVersion7(), Ct));

    public async Task<Result> SendAsync<TCommand>(TCommand command)
        where TCommand : notnull
    {
        await using var scope = Services.CreateAsyncScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        return await UniqueViolation.GuardAsync(() => bus.InvokeAsync<Result>(command, Ct), OrganizationConstraints.Errors);
    }

    public async Task<long> ScalarAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(Settings["ConnectionStrings:Pnmt"]);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync(Ct), System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>La fermeture est exactement celle que donnent les liens de parenté, et chaque institution la sienne.</summary>
    public async Task ShouldBeConsistentAsync()
    {
        const string Expected = """
            WITH RECURSIVE expected (ancestor_id, descendant_id, depth) AS (
                SELECT id, id, 0 FROM organization.unit
                UNION ALL
                SELECT e.ancestor_id, u.id, e.depth + 1
                FROM expected AS e JOIN organization.unit AS u ON u.parent_id = e.descendant_id
            )
            """;
        const string Actual = "SELECT ancestor_id, descendant_id, depth FROM organization.unit_closure";

        (await ScalarAsync($"{Expected} SELECT count(*) FROM (SELECT * FROM expected EXCEPT {Actual}) AS missing")).ShouldBe(0);
        (await ScalarAsync($"{Expected} SELECT count(*) FROM ({Actual} EXCEPT SELECT * FROM expected) AS extra")).ShouldBe(0);
        (await ScalarAsync(
            """
            SELECT count(*) FROM organization.unit AS u
            JOIN organization.unit_closure AS c ON c.descendant_id = u.id
            JOIN organization.unit AS root ON root.id = c.ancestor_id AND root.parent_id IS NULL
            WHERE u.institution_id <> root.id
            """)).ShouldBe(0);
    }

    public static string Unique(string prefix) => $"{prefix} {Guid.NewGuid().ToString("N")[..12]}";

    protected override async Task MigrateAsync()
    {
        await base.MigrateAsync();

        var exitCode = await MigrationRunner.RunAsync(LedgerApiFixture.LedgerServices(Settings["ConnectionStrings:Pnmt"]!));
        exitCode.ShouldBe(0);
    }

    protected override void ConfigureServices(IServiceCollection services, string host)
    {
        services.AddModuleDbContext<LedgerDbContext>(LedgerDbContext.Schema);
        services.ConfigureWolverine(options =>
        {
            options.Discovery.IncludeType(typeof(CreateUnitForTestHandler));
            options.Discovery.IncludeType(typeof(ReadUnitFromOtherModuleHandler));
        });
    }
}
