using Microsoft.EntityFrameworkCore;
using Pnmt.IntegrationTests.Fixtures;
using Pnmt.Organization.Domain.Units;
using Pnmt.SharedKernel;
using Shouldly;

namespace Pnmt.IntegrationTests.Organization;

/// <summary>Table de fermeture, déplacements et verrou de l'arbre sur PostgreSQL.</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class OrganizationTreeTests(OrganizationStoreFixture store) : IClassFixture<OrganizationStoreFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Creation_fills_the_closure_and_the_descendants_view()
    {
        var institution = await store.InstitutionAsync();
        var ufr = await store.ChildAsync(institution, UnitType.Ufr);
        var department = await store.ChildAsync(ufr, UnitType.Department);
        var program = await store.ChildAsync(department, UnitType.Program);

        var depths = await store.QueryAsync(db => db.Closure.Where(c => c.DescendantId == program.Id)
            .ToDictionaryAsync(c => c.AncestorId, c => c.Depth, Ct));

        depths.ShouldBe(
            new Dictionary<Guid, int> { [institution.Id] = 3, [ufr.Id] = 2, [department.Id] = 1, [program.Id] = 0 },
            ignoreOrder: true);
        (await store.ScalarAsync(
            $"SELECT count(*) FROM organization.v_unit_descendants WHERE ancestor_id = '{ufr.Id}'")).ShouldBe(3);
        (await store.ScalarAsync(
            $"SELECT count(*) FROM organization.v_unit_descendants WHERE ancestor_id = '{program.Id}' AND descendant_id = '{program.Id}'"))
            .ShouldBe(1);
        program.InstitutionId.ShouldBe(institution.Id);
        await store.ShouldBeConsistentAsync();
    }

    [Fact]
    public async Task Move_to_another_institution_carries_the_whole_subtree()
    {
        var source = await store.InstitutionAsync();
        var target = await store.InstitutionAsync(type: UnitType.Institute);
        var ufr = await store.ChildAsync(source, UnitType.Ufr);
        var targetFaculty = await store.ChildAsync(target, UnitType.Faculty);
        var department = await store.ChildAsync(ufr, UnitType.Department);
        var laboratory = await store.ChildAsync(department, UnitType.Laboratory);
        var team = await store.ChildAsync(laboratory, UnitType.ResearchTeam);

        var result = await store.UpdateAsync(department.Id, new UnitUpdate { ParentId = targetFaculty.Id, Reason = "Transfert" });

        result.Value.Changes.ShouldBe(["parent"]);
        result.Value.PreviousParentId.ShouldBe(ufr.Id);
        result.Value.NewParentId.ShouldBe(targetFaculty.Id);
        var institutions = await store.QueryAsync(db => db.Units
            .Where(u => u.Id == department.Id || u.Id == laboratory.Id || u.Id == team.Id)
            .Select(u => u.InstitutionId).ToListAsync(Ct));
        institutions.ShouldBe([target.Id, target.Id, target.Id]);
        (await store.ScalarAsync(
            $"SELECT count(*) FROM organization.v_unit_descendants WHERE ancestor_id = '{source.Id}'")).ShouldBe(2);
        var history = await store.QueryAsync(db => db.History.Where(h => h.UnitId == department.Id).ToListAsync(Ct));
        var entry = history.ShouldHaveSingleItem();
        entry.Change.Before.ParentId.ShouldBe(ufr.Id);
        entry.Change.After.ParentId.ShouldBe(targetFaculty.Id);
        entry.Reason.ShouldBe("Transfert");
        await store.ShouldBeConsistentAsync();
    }

    [Fact]
    public async Task Refused_update_writes_nothing()
    {
        var institution = await store.InstitutionAsync();
        var ufr = await store.ChildAsync(institution, UnitType.Ufr);
        var department = await store.ChildAsync(ufr, UnitType.Department);

        async Task<string> CodeAsync(Guid unitId, UnitUpdate update) => (await store.UpdateAsync(unitId, update)).Error.Code;

        (await CodeAsync(ufr.Id, new UnitUpdate { ParentId = department.Id, Reason = "x" })).ShouldBe("organization.invalid-move");
        (await CodeAsync(ufr.Id, new UnitUpdate { ParentId = ufr.Id, Reason = "x" })).ShouldBe("organization.invalid-move");
        (await CodeAsync(institution.Id, new UnitUpdate { ParentId = ufr.Id, Reason = "x" })).ShouldBe("organization.invalid-move");
        (await CodeAsync(department.Id, new UnitUpdate { ParentId = Guid.CreateVersion7(), Reason = "x" }))
            .ShouldBe("organization.not-found");
        (await CodeAsync(Guid.CreateVersion7(), new UnitUpdate { Name = "n", Reason = "x" })).ShouldBe("organization.not-found");
        (await CodeAsync(ufr.Id, new UnitUpdate { Active = false, Reason = "x" })).ShouldBe("organization.has-active-children");
        (await store.ScalarAsync(
            $"SELECT count(*) FROM organization.unit_history WHERE unit_id IN ('{institution.Id}', '{ufr.Id}', '{department.Id}')"))
            .ShouldBe(0);
        await store.ShouldBeConsistentAsync();
    }

    [Fact]
    public async Task Writing_the_tree_outside_a_transaction_is_refused()
    {
        await Should.ThrowAsync<InvalidOperationException>(() => store.QueryAsync(async db =>
        {
            await new Pnmt.Organization.Infrastructure.UnitTree(db, TimeProvider.System).LockAsync(Ct);
            return true;
        }));
    }

    [Fact]
    public async Task Child_created_during_a_move_waits_and_gets_the_new_ancestors()
    {
        var institution = await store.InstitutionAsync();
        var from = await store.ChildAsync(institution, UnitType.Ufr);
        var to = await store.ChildAsync(institution, UnitType.Ufr);
        var department = await store.ChildAsync(from, UnitType.Department);

        var program = await RaceAsync(
            tree => tree.UpdateAsync(department.Id, new UnitUpdate { ParentId = to.Id, Reason = "x" }, changedBy: null, Ct),
            tree => tree.CreateChildAsync(department.Id, new NewUnit(UnitType.Program, "Filière"), Ct));

        program.IsSuccess.ShouldBeTrue();
        (await store.ScalarAsync(
            $"SELECT count(*) FROM organization.unit_closure WHERE descendant_id = '{program.Value.Id}' AND ancestor_id = '{to.Id}'"))
            .ShouldBe(1);
        await store.ShouldBeConsistentAsync();
    }

    [Fact]
    public async Task Concurrent_moves_are_serialized_and_leave_a_consistent_tree()
    {
        var institution = await store.InstitutionAsync();
        var other = await store.InstitutionAsync();
        var ufr = await store.ChildAsync(institution, UnitType.Ufr);
        var faculty = await store.ChildAsync(other, UnitType.Faculty);
        var department = await store.ChildAsync(institution, UnitType.Ufr);
        var laboratory = await store.ChildAsync(ufr, UnitType.Laboratory);

        // Le second déplacement attend le premier, puis part de sa nouvelle position.
        var second = await RaceAsync(
            tree => tree.UpdateAsync(laboratory.Id, new UnitUpdate { ParentId = faculty.Id, Reason = "x" }, changedBy: null, Ct),
            tree => tree.UpdateAsync(laboratory.Id, new UnitUpdate { ParentId = department.Id, Reason = "y" }, changedBy: null, Ct));

        second.IsSuccess.ShouldBeTrue();
        second.Value.PreviousParentId.ShouldBe(faculty.Id);
        await store.ShouldBeConsistentAsync();
    }

    [Fact]
    public async Task Child_created_during_a_deactivation_waits_and_is_refused()
    {
        var institution = await store.InstitutionAsync();
        var ufr = await store.ChildAsync(institution, UnitType.Ufr);

        var child = await RaceAsync(
            tree => tree.UpdateAsync(ufr.Id, new UnitUpdate { Active = false, Reason = "x" }, changedBy: null, Ct),
            tree => tree.CreateChildAsync(ufr.Id, new NewUnit(UnitType.Department, "Département"), Ct));

        child.Error.Code.ShouldBe("validation.failed");
        (await store.ScalarAsync($"SELECT count(*) FROM organization.unit WHERE parent_id = '{ufr.Id}'")).ShouldBe(0);
    }

    [Fact]
    public async Task Wolverine_handler_writes_unit_and_closure_in_its_transaction()
    {
        var institution = await store.InstitutionAsync();

        var created = await store.SendAsync(new CreateUnitForTest(institution.Id, UnitType.Ufr, "UFR unique"));
        var duplicate = await store.SendAsync(new CreateUnitForTest(institution.Id, UnitType.Ufr, "ufr UNIQUE"));

        created.IsSuccess.ShouldBeTrue();
        duplicate.Error.Code.ShouldBe("organization.duplicate");
        duplicate.Error.Category.ShouldBe(ErrorCategory.Conflict);
        (await store.ScalarAsync($"SELECT count(*) FROM organization.unit WHERE parent_id = '{institution.Id}'")).ShouldBe(1);
        await store.ShouldBeConsistentAsync();
    }

    /// <summary>
    /// Exécute <paramref name="first"/> sans la valider, lance <paramref name="second"/>, constate qu'elle attend,
    /// puis valide la première : sans le verrou de l'arbre, la seconde n'attendrait pas.
    /// </summary>
    private async Task<TSecond> RaceAsync<TFirst, TSecond>(
        Func<Pnmt.Organization.Application.Units.IUnitTree, Task<TFirst>> first,
        Func<Pnmt.Organization.Application.Units.IUnitTree, Task<TSecond>> second)
        where TFirst : Result
    {
        var waiting = await store.InTransactionAsync(async (tree, _) =>
        {
            (await first(tree)).IsSuccess.ShouldBeTrue();
            var other = Task.Run(() => store.InTransactionAsync((otherTree, _) => second(otherTree)), Ct);
            await Poll.UntilNotNullAsync(async () =>
                await store.ScalarAsync("SELECT count(*) FROM pg_locks WHERE locktype = 'advisory' AND NOT granted") == 1
                    ? "waiting"
                    : null);
            other.IsCompleted.ShouldBeFalse();
            return (Pending: other, Done: true);
        });

        return await waiting.Pending;
    }
}
