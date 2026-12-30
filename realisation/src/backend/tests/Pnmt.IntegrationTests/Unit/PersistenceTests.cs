using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pnmt.Infrastructure.Common.Persistence;
using Pnmt.IntegrationTests.Platform;
using Pnmt.SharedKernel;
using Shouldly;

namespace Pnmt.IntegrationTests.Unit;

/// <summary>Tests sans Docker : ordre et échec des migrations, fabrique de conception, violation d'unicité.</summary>
public sealed class PersistenceTests
{
    [Fact]
    public void Migration_order_does_not_depend_on_registration_order()
    {
        string[] registered = ["zeta", "notification", "audit", "catalog", "access", "organization"];

        var sorted = MigrationRunner.Sort(registered.Select(schema => new ModuleDbContextRegistration(schema, typeof(DbContext))));

        sorted.Select(registration => registration.Schema)
            .ShouldBe(["organization", "access", "audit", "notification", "catalog", "zeta"]);
    }

    [Fact]
    public async Task Migration_without_any_context_succeeds()
    {
        var exitCode = await MigrationRunner.RunAsync(
            new ServiceCollection().AddLogging(), TestContext.Current.CancellationToken);

        exitCode.ShouldBe(0);
    }

    [Fact]
    public async Task Migration_failure_returns_a_non_zero_exit_code()
    {
        var services = LedgerApiFixture.LedgerServices("Host=127.0.0.1;Port=1;Database=pnmt;Username=none;Timeout=2");

        var exitCode = await MigrationRunner.RunAsync(services, TestContext.Current.CancellationToken);

        exitCode.ShouldBe(1);
    }

    [Fact]
    public void Design_time_factory_builds_the_context_without_database()
    {
        using var context = new LedgerDbContextFactory().CreateDbContext([]);

        var entity = context.Model.FindEntityType(typeof(LedgerEntry))!;
        entity.GetSchema().ShouldBe("testledger");
        entity.FindProperty(nameof(LedgerEntry.OwnerLabel))!
            .GetColumnName(StoreObjectIdentifier.Table("ledger_entry", "testledger")).ShouldBe("owner_label");
        context.Database.HasPendingModelChanges().ShouldBeFalse();
    }

    [Theory]
    [InlineData("23505", "ux_known", true)]
    [InlineData("23505", "ux_other", false)]
    [InlineData("23503", "ux_known", false)]
    public void Unique_violation_is_recognised_by_constraint_name(string sqlState, string constraint, bool translated)
    {
        var error = new Error(ErrorCodes.OrganizationDuplicate, "Déjà utilisé.", ErrorCategory.Conflict);
        var postgres = new PostgresException("message", "ERROR", "ERROR", sqlState, constraintName: constraint);

        var found = UniqueViolation.Find(
            new DbUpdateException("save failed", postgres),
            new Dictionary<string, Error>(StringComparer.Ordinal) { ["ux_known"] = error });

        found.ShouldBe(translated ? error : null);
    }

    [Fact]
    public async Task Guard_lets_an_unrelated_failure_through()
    {
        var failure = new InvalidOperationException("unrelated");

        var thrown = await Should.ThrowAsync<InvalidOperationException>(() => UniqueViolation.GuardAsync(
            () => Task.FromException<Result>(failure), new Dictionary<string, Error>(StringComparer.Ordinal)));

        thrown.ShouldBeSameAs(failure);
    }
}
