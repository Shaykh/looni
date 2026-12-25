using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Pnmt.Infrastructure.Common.Persistence;
using Pnmt.IntegrationTests.Fixtures;
using Pnmt.IntegrationTests.Platform;
using Pnmt.Organization.Application.Disciplines;
using Pnmt.Organization.Contracts;
using Pnmt.Organization.Domain.Disciplines;
using Pnmt.Organization.Domain.Settings;
using Pnmt.Organization.Domain.Units;
using Pnmt.Organization.Infrastructure;
using Shouldly;

namespace Pnmt.IntegrationTests.Organization;

/// <summary>Contraintes, correspondances et façade sur PostgreSQL.</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class OrganizationPersistenceTests(OrganizationStoreFixture store) : IClassFixture<OrganizationStoreFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Migration_matches_the_model_and_can_be_reverted()
    {
        var settings = await store.Containers.CreateIsolatedSettingsAsync();
        var services = LedgerApiFixture.LedgerServices(settings["ConnectionStrings:Pnmt"]!);
        services.AddModuleDbContext<OrganizationDbContext>("organization");
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrganizationDbContext>();
        var migrator = db.GetService<IMigrator>();

        db.Database.HasPendingModelChanges().ShouldBeFalse();
        await migrator.MigrateAsync(cancellationToken: Ct);
        await migrator.MigrateAsync(Migration.InitialDatabase, Ct);
        await migrator.MigrateAsync(cancellationToken: Ct);

        (await db.Database.GetAppliedMigrationsAsync(Ct)).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Every_mapped_constraint_exists_under_its_name()
    {
        foreach (var name in OrganizationConstraints.Errors.Keys)
        {
            (await store.ScalarAsync(
                $"SELECT count(*) FROM pg_indexes WHERE schemaname = 'organization' AND indexname = '{name}'"))
                .ShouldBe(1, name);
        }
    }

    [Fact]
    public async Task Institution_name_and_acronym_are_unique_among_active_ones_whatever_the_case()
    {
        var first = await CreateInstitutionAsync("Université Unique", "UNIQ");

        (await ViolationAsync(() => CreateInstitutionAsync("université UNIQUE", "AUTRE"))).ShouldBe("organization.duplicate");
        (await ViolationAsync(() => CreateInstitutionAsync("Autre nom", "uniq"))).ShouldBe("organization.duplicate");

        await store.UpdateAsync(first.Id, new UnitUpdate { Active = false, Reason = "x" });
        await CreateInstitutionAsync("Université Unique", "UNIQ");

        (await ViolationAsync(() => store.UpdateAsync(first.Id, new UnitUpdate { Active = true, Reason = "x" })))
            .ShouldBe("organization.duplicate");
    }

    [Fact]
    public async Task Sibling_names_are_unique_on_creation_rename_move_and_reactivation()
    {
        var institution = await store.InstitutionAsync();
        var sciences = await store.ChildAsync(institution, UnitType.Ufr, "Sciences");
        var letters = await store.ChildAsync(institution, UnitType.Ufr, "Lettres");
        await store.ChildAsync(sciences, UnitType.Department, "Physique");
        var other = await store.ChildAsync(letters, UnitType.Department, "PHYSIQUE");

        (await ViolationAsync(() => store.ChildAsync(institution, UnitType.Ufr, "SCIENCES"))).ShouldBe("organization.duplicate");
        (await ViolationAsync(() => store.UpdateAsync(letters.Id, new UnitUpdate { Name = "sciences", Reason = "x" })))
            .ShouldBe("organization.duplicate");
        (await ViolationAsync(() => store.UpdateAsync(other.Id, new UnitUpdate { ParentId = sciences.Id, Reason = "x" })))
            .ShouldBe("organization.duplicate");

        await store.UpdateAsync(other.Id, new UnitUpdate { Active = false, Reason = "x" });
        (await ViolationAsync(() => store.UpdateAsync(other.Id, new UnitUpdate { ParentId = sciences.Id, Active = true, Reason = "x" })))
            .ShouldBe("organization.duplicate");
        await store.ShouldBeConsistentAsync();
    }

    [Theory]
    [InlineData(Sector.Public, "public")]
    [InlineData(Sector.Private, "private")]
    public async Task Sector_is_stored_under_its_contract_code(Sector sector, string code)
    {
        var name = $"Institut {code} {Guid.NewGuid():N}";
        var created = await store.InTransactionAsync(async (tree, _) => (await tree.CreateInstitutionAsync(
            new NewInstitution(UnitType.Institute, name, Guid.NewGuid().ToString("N")[..20], sector), Ct)).Value);

        (await store.ScalarAsync(
            $"SELECT count(*) FROM organization.unit WHERE id = '{created.Id}' AND sector = '{code}'")).ShouldBe(1);
        (await store.QueryAsync(db => db.Units.AsNoTracking().SingleAsync(u => u.Id == created.Id, Ct)))
            .Sector.ShouldBe(sector);
    }

    [Fact]
    public async Task Discipline_code_is_unique_whatever_the_case()
    {
        await AddDisciplineAsync("MATH");

        (await ViolationAsync(() => AddDisciplineAsync("math"))).ShouldBe("discipline.duplicate-code");
    }

    [Fact]
    public async Task Discipline_parent_comes_with_its_ancestors()
    {
        var domain = await AddDisciplineAsync("DOM");
        var child = await AddDisciplineAsync("DOM-1", domain);

        var found = await FindParentAsync(child.Id);

        found!.AncestorIds.ShouldBe([domain.Id]);
        (await FindParentAsync(Guid.CreateVersion7())).ShouldBeNull();
    }

    [Fact]
    public async Task Email_domain_belongs_to_one_institution_even_when_declared_simultaneously()
    {
        var first = await store.InstitutionAsync();
        var second = await store.InstitutionAsync();

        var results = await Task.WhenAll(
            ViolationOrNullAsync(() => AddSettingsAsync(first.Id, "race.test.invalid")),
            ViolationOrNullAsync(() => AddSettingsAsync(second.Id, "RACE.test.invalid")));

        results.Count(code => code is null).ShouldBe(1);
        results.Count(code => string.Equals(code, "organization.email-domain-taken", StringComparison.Ordinal)).ShouldBe(1);
    }

    [Fact]
    public async Task Settings_round_trip_and_their_version_changes_when_only_domains_change()
    {
        var institution = await store.InstitutionAsync();
        var ufr = await store.ChildAsync(institution, UnitType.Ufr);
        await AddSettingsAsync(institution.Id, "a.test.invalid");
        var before = await LoadSettingsAsync(institution.Id);
        SettingsDefinition definition = new(
            [
                new ValidationLevel(1, ValidationLevelKind.SupervisorOpinion),
                new ValidationLevel(2, ValidationLevelKind.Validator, ufr.Id),
            ],
            new DefaultAccessPolicy(AccessLevel.Institution, AccessLevel.None, RecordVisibility.Hidden, "CC-BY-4.0"),
            ["b.test.invalid"],
            ["keywords"]);

        await UpdateSettingsAsync(institution.Id, definition);
        var after = await LoadSettingsAsync(institution.Id);
        await UpdateSettingsAsync(institution.Id, definition with { EmailDomains = ["c.test.invalid"] });
        var last = await LoadSettingsAsync(institution.Id);

        after.ValidationLevels.ShouldBe(definition.ValidationLevels);
        after.DefaultAccessPolicy.ShouldBe(definition.DefaultAccessPolicy);
        after.AdditionalRequiredFields.ShouldBe(["keywords"]);
        after.EmailDomains.ShouldHaveSingleItem().Domain.ShouldBe("b.test.invalid");
        after.Version.ShouldNotBe(before.Version);
        last.Version.ShouldNotBe(after.Version);
        last.EmailDomains.ShouldHaveSingleItem().Domain.ShouldBe("c.test.invalid");
    }

    [Fact]
    public async Task Facade_answers_the_other_modules()
    {
        var institution = await store.InstitutionAsync("Université Façade");
        var ufr = await store.ChildAsync(institution, UnitType.Ufr, "UFR Façade");
        await AddSettingsAsync(institution.Id, "facade.test.invalid");
        await using var scope = store.Services.CreateAsyncScope();
        var facade = scope.ServiceProvider.GetRequiredService<IOrganizationModule>();

        (await facade.GetUnitAsync(ufr.Id, Ct)).ShouldBe(new OrganizationUnitSummary(
            ufr.Id, institution.Id, institution.Id, "ufr", "UFR Façade", Acronym: null, Active: true));
        (await facade.GetUnitAsync(Guid.CreateVersion7(), Ct)).ShouldBeNull();
        (await facade.GetUnitNamesAsync([institution.Id, ufr.Id, Guid.CreateVersion7()], Ct)).ShouldBe(
            new Dictionary<Guid, string> { [institution.Id] = "Université Façade", [ufr.Id] = "UFR Façade" },
            ignoreOrder: true);
        (await facade.IsAncestorOrSelfAsync(institution.Id, ufr.Id, Ct)).ShouldBeTrue();
        (await facade.IsAncestorOrSelfAsync(ufr.Id, ufr.Id, Ct)).ShouldBeTrue();
        (await facade.IsAncestorOrSelfAsync(ufr.Id, institution.Id, Ct)).ShouldBeFalse();
        (await facade.FindInstitutionByEmailDomainAsync("@FACADE.test.invalid", Ct)).ShouldBe(institution.Id);
        (await facade.FindInstitutionByEmailDomainAsync("sub.facade.test.invalid", Ct)).ShouldBeNull();
        (await facade.IsActiveInstitutionAsync(institution.Id, Ct)).ShouldBeTrue();
        (await facade.IsActiveInstitutionAsync(ufr.Id, Ct)).ShouldBeFalse();

        await store.UpdateAsync(ufr.Id, new UnitUpdate { Active = false, Reason = "x" });
        await store.UpdateAsync(institution.Id, new UnitUpdate { Active = false, Reason = "x" });

        (await facade.FindInstitutionByEmailDomainAsync("facade.test.invalid", Ct)).ShouldBeNull();
        (await facade.IsActiveInstitutionAsync(institution.Id, Ct)).ShouldBeFalse();
    }

    [Fact]
    public async Task Handler_of_another_module_can_use_the_facade_with_its_own_context()
    {
        var institution = await store.InstitutionAsync();
        var entryId = Guid.CreateVersion7();

        var result = await store.SendAsync(new ReadUnitFromOtherModule(entryId, institution.Id));

        result.IsSuccess.ShouldBeTrue();
        (await store.ScalarAsync($"SELECT count(*) FROM testledger.ledger_entry WHERE id = '{entryId}'")).ShouldBe(1);
    }

    private Task<OrganizationUnit> CreateInstitutionAsync(string name, string acronym) => store.InTransactionAsync(
        async (tree, _) => (await tree.CreateInstitutionAsync(
            new NewInstitution(UnitType.University, name, acronym, Sector.Public), Ct)).Value);

    private Task<Discipline> AddDisciplineAsync(string code, Discipline? parent = null) => store.InTransactionAsync((_, db) =>
    {
        var discipline = Discipline.Create(
            code, code, parent?.Id, parent is null ? null : new DisciplineParent(parent.Id, []), active: true,
            DateTimeOffset.UtcNow).Value;
        db.Disciplines.Add(discipline);
        return Task.FromResult(discipline);
    });

    private async Task<DisciplineParent?> FindParentAsync(Guid id)
    {
        await using var scope = store.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrganizationDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(Ct);
        return await scope.ServiceProvider.GetRequiredService<IDisciplineHierarchy>().LockAndFindParentAsync(id, Ct);
    }

    private Task<bool> AddSettingsAsync(Guid institutionId, string domain) => store.InTransactionAsync((_, db) =>
    {
        db.Settings.Add(InstitutionSettings.CreateDefault(institutionId, [domain], DateTimeOffset.UtcNow).Value);
        return Task.FromResult(true);
    });

    private Task<bool> UpdateSettingsAsync(Guid institutionId, SettingsDefinition definition) =>
        store.InTransactionAsync(async (_, db) =>
        {
            var settings = await db.Settings.Include(s => s.EmailDomains).SingleAsync(s => s.Id == institutionId, Ct);
            var units = await db.Units.Where(u => u.InstitutionId == institutionId).Select(u => u.Id).ToListAsync(Ct);
            settings.Replace(definition, units.ToHashSet(), DateTimeOffset.UtcNow).IsSuccess.ShouldBeTrue();
            return true;
        });

    private Task<InstitutionSettings> LoadSettingsAsync(Guid institutionId) => store.QueryAsync(db =>
        db.Settings.AsNoTracking().Include(s => s.EmailDomains).SingleAsync(s => s.Id == institutionId, Ct));

    private static async Task<string?> ViolationOrNullAsync<T>(Func<Task<T>> action)
    {
        try
        {
            await action();
            return null;
        }
        catch (Exception exception) when (UniqueViolation.Find(exception, OrganizationConstraints.Errors) is not null)
        {
            return UniqueViolation.Find(exception, OrganizationConstraints.Errors)!.Code;
        }
    }

    private static async Task<string> ViolationAsync<T>(Func<Task<T>> action) =>
        (await ViolationOrNullAsync(action)).ShouldNotBeNull();
}
