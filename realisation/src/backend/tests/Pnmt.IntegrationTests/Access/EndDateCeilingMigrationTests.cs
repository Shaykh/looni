using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Pnmt.Access.Infrastructure;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

namespace Pnmt.IntegrationTests.Access;

/// <summary>Reprise des dates de fin déjà en base, sur une base remplie (RG-018).</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class EndDateCeilingMigrationTests(AccessApiFixture api) : IClassFixture<AccessApiFixture>
{
    [Fact]
    public async Task RG018_Existing_end_dates_become_ceilings()
    {
        using var dated = await api.ActorAsync(new SubjectAssignment(Role.Reader, ScopeUnitId: null));
        using var undated = await api.ActorAsync(new SubjectAssignment(Role.Reader, ScopeUnitId: null));
        await using var scope = api.Services.CreateAsyncScope();
        var migrator = scope.ServiceProvider.GetRequiredService<AccessDbContext>().GetService<IMigrator>();
        await migrator.MigrateAsync("AddGroup3ReviewRules", TestContext.Current.CancellationToken);
        await api.SqlAsync(
            $"UPDATE access.user_profile SET account_end_date = DATE '2030-06-30' WHERE id = '{dated.UserId}'");

        await migrator.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);

        (await api.ScalarAsync(
            "SELECT count(*) FROM access.user_profile WHERE id = @user AND national_end_date_ceiling = DATE '2030-06-30'",
            ("user", dated.UserId))).ShouldBe(1);
        (await api.ScalarAsync(
            "SELECT count(*) FROM access.user_profile WHERE id = @user AND national_end_date_ceiling IS NULL",
            ("user", undated.UserId))).ShouldBe(1);
    }
}
