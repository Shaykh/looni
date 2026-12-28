using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;
using static Pnmt.IntegrationTests.Organization.OrganizationApiFixture;

namespace Pnmt.IntegrationTests.Organization;

[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class UnitStructureTests(OrganizationApiFixture api) : IClassFixture<OrganizationApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task US002_Units_are_nested_under_the_institution()
    {
        var (institution, admin) = await InstitutionWithAdminAsync();

        var ufr = await ChildAsync(admin.Client, institution, "ufr", "UFR Sciences");
        var department = await ChildAsync(admin.Client, ufr, "department", "Mathématiques");

        var children = await GetAsync(admin.Client, $"{Institutions}?parentId={institution}");
        children.EnumerateArray().ShouldHaveSingleItem().GetProperty("id").GetGuid().ShouldBe(ufr);
        var below = (await GetAsync(admin.Client, $"{Institutions}?parentId={ufr}")).EnumerateArray().ShouldHaveSingleItem();
        below.GetProperty("id").GetGuid().ShouldBe(department);
        below.GetProperty("institutionId").GetGuid().ShouldBe(institution);

        var published = (await api.EventsOfAsync(department, 1)).ShouldHaveSingleItem().GetProperty("payload");
        published.GetProperty("parentId").GetGuid().ShouldBe(ufr);
        (await api.AuditCountAsync("organization.create-unit", department, "success")).ShouldBe(1);

        using var duplicate = await admin.Client.PostAsJsonAsync(
            $"{UnitPath(institution)}/children", new { type = "ufr", name = "ufr sciences" }, Ct);
        await ShouldBeProblemAsync(duplicate, HttpStatusCode.Conflict, "organization.duplicate");
    }

    [Fact]
    public async Task US002_Invalid_parent_type_is_refused()
    {
        var (institution, admin) = await InstitutionWithAdminAsync();
        var department = await ChildAsync(admin.Client, await ChildAsync(admin.Client, institution, "ufr"), "department");

        using var response = await admin.Client.PostAsJsonAsync(
            $"{UnitPath(department)}/children", new { type = "ufr", name = "UFR" }, Ct);

        await ShouldBeProblemAsync(response, HttpStatusCode.UnprocessableEntity, "organization.invalid-parent-type");
        (await GetAsync(admin.Client, $"{Institutions}?parentId={department}")).GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task US002_Unit_of_another_institution_is_out_of_scope()
    {
        var (_, admin) = await InstitutionWithAdminAsync();
        var (other, otherAdmin) = await InstitutionWithAdminAsync();
        var ufr = await ChildAsync(otherAdmin.Client, other, "ufr", "UFR Lettres");

        using var update = await PatchUnitAsync(admin.Client, ufr, new { name = "Autre", changeReason = "x" });
        using var create = await admin.Client.PostAsJsonAsync(
            $"{UnitPath(ufr)}/children", new { type = "department", name = "Département" }, Ct);
        using var history = await admin.Client.GetAsync(new Uri(UnitPath(ufr) + "/history", UriKind.Relative), Ct);
        using var settings = await admin.Client.GetAsync(new Uri(SettingsPath(other), UriKind.Relative), Ct);

        foreach (var response in new[] { update, create, history, settings })
        {
            await ShouldBeProblemAsync(response, HttpStatusCode.Forbidden, "access.out-of-scope");
        }

        (await GetAsync(admin.Client, UnitPath(ufr))).GetProperty("name").GetString().ShouldBe("UFR Lettres");
        // Une seule entrée par refus rendu par le handler.
        (await api.AuditCountAsync("organization.update-unit", ufr, "denied")).ShouldBe(1);
        (await api.AuditCountAsync("organization.create-unit", ufr, "denied")).ShouldBe(1);
    }

    [Fact]
    public async Task US002_Unit_with_active_children_cannot_be_deactivated()
    {
        var (institution, admin) = await InstitutionWithAdminAsync();
        var ufr = await ChildAsync(admin.Client, institution, "ufr");
        var department = await ChildAsync(admin.Client, ufr, "department");
        var deactivation = new { active = false, changeReason = "Fermeture" };

        using var refused = await PatchUnitAsync(admin.Client, ufr, deactivation);
        await ShouldBeProblemAsync(refused, HttpStatusCode.Conflict, "organization.has-active-children");

        using var child = await PatchUnitAsync(admin.Client, department, deactivation);
        child.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var accepted = await PatchUnitAsync(admin.Client, ufr, deactivation);
        var body = await ShouldBeAsync(accepted, HttpStatusCode.OK);
        body.GetProperty("active").GetBoolean().ShouldBeFalse();
        body.GetProperty("validTo").ValueKind.ShouldBe(JsonValueKind.String);

        // Les surfaces publiques et la liste par défaut ne montrent que l'actif.
        using var anonymous = api.CreateClient();
        (await GetAsync(anonymous, $"{PublicInstitutions}?parentId={institution}")).GetArrayLength().ShouldBe(0);
        (await GetAsync(admin.Client, $"{Institutions}?parentId={institution}")).GetArrayLength().ShouldBe(0);
        (await GetAsync(admin.Client, $"{Institutions}?parentId={institution}&includeInactive=true")).GetArrayLength().ShouldBe(1);

        var updated = (await api.EventsOfAsync(ufr, 2))[^1].GetProperty("payload");
        updated.GetProperty("changes").EnumerateArray().ShouldHaveSingleItem().GetString().ShouldBe("active");
    }

    [Fact]
    public async Task Roots_only_lists_institutions_and_excludes_a_parent()
    {
        var (institution, admin) = await InstitutionWithAdminAsync();
        // Même type qu'un établissement possible : le filtre porte sur le niveau, pas sur le type.
        var school = await ChildAsync(admin.Client, institution, "school");

        var roots = (await GetAsync(admin.Client, $"{Institutions}?rootsOnly=true")).EnumerateArray().ToArray();
        var ids = roots.Select(unit => unit.GetProperty("id").GetGuid()).ToArray();
        ids.ShouldContain(institution);
        ids.ShouldNotContain(school);
        roots.Any(unit => unit.TryGetProperty("parentId", out var parent) && parent.ValueKind != JsonValueKind.Null).ShouldBeFalse();
        var all = await GetAsync(admin.Client, $"{Institutions}?rootsOnly=false");
        all.EnumerateArray().Select(unit => unit.GetProperty("id").GetGuid()).ShouldContain(school);

        using var contradictory = await admin.Client.GetAsync(
            new Uri($"{Institutions}?rootsOnly=true&parentId={institution}", UriKind.Relative), Ct);
        var problem = await ShouldBeProblemAsync(contradictory, HttpStatusCode.UnprocessableEntity, "validation.failed");
        problem.GetProperty("errors").TryGetProperty("rootsOnly", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Public_roots_only_lists_active_institutions_without_authentication()
    {
        var (institution, admin) = await InstitutionWithAdminAsync();
        var school = await ChildAsync(admin.Client, institution, "school");
        using var anonymous = api.CreateClient();

        var ids = (await GetAsync(anonymous, $"{PublicInstitutions}?rootsOnly=true")).EnumerateArray()
            .Select(unit => unit.GetProperty("id").GetGuid()).ToArray();
        ids.ShouldContain(institution);
        ids.ShouldNotContain(school);

        using var contradictory = await anonymous.GetAsync(
            new Uri($"{PublicInstitutions}?rootsOnly=true&parentId={institution}", UriKind.Relative), Ct);
        await ShouldBeProblemAsync(contradictory, HttpStatusCode.UnprocessableEntity, "validation.failed");
    }

    [Fact]
    public async Task US002_Renamed_unit_shows_its_new_name()
    {
        var (institution, admin) = await InstitutionWithAdminAsync();
        var ufr = await ChildAsync(admin.Client, institution, "ufr");
        var department = await ChildAsync(admin.Client, ufr, "department", "Ancien nom");

        using var missingReason = await PatchUnitAsync(admin.Client, department, new { name = "Nouveau nom" });
        var problem = await ShouldBeProblemAsync(missingReason, HttpStatusCode.UnprocessableEntity, "validation.failed");
        problem.GetProperty("errors").TryGetProperty("changeReason", out _).ShouldBeTrue();

        using var renamed = await PatchUnitAsync(
            admin.Client, department, new { name = "Nouveau nom", changeReason = "Arrêté" });
        renamed.StatusCode.ShouldBe(HttpStatusCode.OK);

        (await GetAsync(admin.Client, UnitPath(department))).GetProperty("name").GetString().ShouldBe("Nouveau nom");
        var found = await GetAsync(admin.Client, $"{Institutions}?parentId={ufr}&q=nouveau");
        found.EnumerateArray().ShouldHaveSingleItem().GetProperty("id").GetGuid().ShouldBe(department);
        // Les caractères génériques saisis sont cherchés tels quels.
        (await GetAsync(admin.Client, $"{Institutions}?parentId={ufr}&q=%25")).GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task US002_Invalid_move_is_refused()
    {
        var (institution, admin) = await InstitutionWithAdminAsync();
        var (other, _) = await InstitutionWithAdminAsync();
        var ufr = await ChildAsync(admin.Client, institution, "ufr");
        var department = await ChildAsync(admin.Client, ufr, "department");
        var program = await ChildAsync(admin.Client, department, "program");

        foreach (var target in new[] { department, program })
        {
            using var response = await PatchUnitAsync(admin.Client, department, new { parentId = target, changeReason = "x" });
            await ShouldBeProblemAsync(response, HttpStatusCode.UnprocessableEntity, "organization.invalid-move");
        }

        using var elsewhere = await PatchUnitAsync(admin.Client, ufr, new { parentId = other, changeReason = "x" });
        await ShouldBeProblemAsync(elsewhere, HttpStatusCode.Forbidden, "access.out-of-scope");
        (await GetAsync(admin.Client, UnitPath(ufr))).GetProperty("parentId").GetGuid().ShouldBe(institution);
    }

    [Fact]
    public async Task US003_Laboratory_and_team_are_listed_by_type()
    {
        var (institution, admin) = await InstitutionWithAdminAsync();
        var ufr = await ChildAsync(admin.Client, institution, "ufr");

        var laboratory = await ChildAsync(admin.Client, ufr, "laboratory");
        var team = await ChildAsync(admin.Client, laboratory, "research_team");

        var laboratories = await GetAsync(admin.Client, $"{Institutions}?parentId={ufr}&type=laboratory");
        laboratories.EnumerateArray().ShouldHaveSingleItem().GetProperty("id").GetGuid().ShouldBe(laboratory);
        var teams = await GetAsync(admin.Client, $"{Institutions}?type=research_team");
        teams.EnumerateArray().Select(unit => unit.GetProperty("id").GetGuid()).ShouldContain(team);
        teams.EnumerateArray().ShouldAllBe(unit => unit.GetProperty("type").GetString() == "research_team");

        using var unknown = await admin.Client.GetAsync(new Uri(Institutions + "?type=chair", UriKind.Relative), Ct);
        unknown.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task US004_History_shows_rename_and_move()
    {
        var (institution, admin) = await InstitutionWithAdminAsync();
        var first = await ChildAsync(admin.Client, institution, "ufr");
        var second = await ChildAsync(admin.Client, institution, "ufr");
        var department = await ChildAsync(admin.Client, first, "department", "Avant");

        using var renamed = await PatchUnitAsync(admin.Client, department, new { name = "Après", changeReason = "Renommage" });
        renamed.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var moved = await PatchUnitAsync(admin.Client, department, new { parentId = second, changeReason = "Rattachement" });
        moved.StatusCode.ShouldBe(HttpStatusCode.OK);

        var history = (await GetAsync(admin.Client, UnitPath(department) + "/history")).EnumerateArray().ToArray();

        history.Select(entry => entry.GetProperty("comment").GetString()).ShouldBe(["Renommage", "Rattachement"]);
        history.ShouldAllBe(entry => entry.GetProperty("actorDisplayName").GetString() == "Compte de test");
        history.ShouldAllBe(entry => entry.GetProperty("action").GetString() == "organization.update-unit");
        history[0].GetProperty("occurredAt").GetDateTimeOffset()
            .ShouldBeLessThanOrEqualTo(history[1].GetProperty("occurredAt").GetDateTimeOffset());
        var name = history[0].GetProperty("changes").EnumerateArray().ShouldHaveSingleItem();
        name.GetProperty("field").GetString().ShouldBe("name");
        name.GetProperty("before").GetString().ShouldBe("Avant");
        name.GetProperty("after").GetString().ShouldBe("Après");
        var parent = history[1].GetProperty("changes").EnumerateArray().ShouldHaveSingleItem();
        parent.GetProperty("field").GetString().ShouldBe("parentId");
        parent.GetProperty("before").GetGuid().ShouldBe(first);
        parent.GetProperty("after").GetGuid().ShouldBe(second);

        var move = (await api.EventsOfAsync(department, 3))[^1].GetProperty("payload");
        move.GetProperty("previousParentId").GetGuid().ShouldBe(first);
        move.GetProperty("newParentId").GetGuid().ShouldBe(second);
    }

    [Fact]
    public async Task Unknown_unit_is_not_found()
    {
        var national = await api.NationalAsync();
        var unknown = Guid.CreateVersion7();

        using var read = await national.Client.GetAsync(new Uri(UnitPath(unknown), UriKind.Relative), Ct);
        await ShouldBeProblemAsync(read, HttpStatusCode.NotFound, "organization.not-found");
        using var update = await SendAsync(national.Client, HttpMethod.Patch, UnitPath(unknown), new { name = "x" }, etag: null);
        await ShouldBeProblemAsync(update, HttpStatusCode.NotFound, "organization.not-found");
        using var create = await national.Client.PostAsJsonAsync(
            $"{UnitPath(unknown)}/children", new { type = "ufr", name = "UFR" }, Ct);
        await ShouldBeProblemAsync(create, HttpStatusCode.NotFound, "organization.not-found");
    }

    private async Task<(Guid Institution, Actor Admin)> InstitutionWithAdminAsync()
    {
        var national = await api.NationalAsync();
        var institution = await InstitutionAsync(national.Client);
        return (institution, await api.AdminOfAsync(institution));
    }
}
