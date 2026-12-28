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
public sealed class InstitutionTests(OrganizationApiFixture api) : IClassFixture<OrganizationApiFixture>
{
    private static readonly string[] InvalidDomains = ["not a domain"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task US001_Institution_is_created_active_and_publicly_listed()
    {
        var national = await api.NationalAsync();
        var domain = UniqueDomain();

        using var response = await national.Client.PostAsJsonAsync(
            Institutions,
            new
            {
                name = "Université Alassane Ouattara",
                acronym = "UAO",
                type = "university",
                sector = "public",
                city = "Bouaké",
                website = "https://uao.example",
                emailDomains = new[] { "@" + domain.ToUpperInvariant() },
            },
            Ct);

        var created = await ShouldBeAsync(response, HttpStatusCode.Created);
        var id = created.GetProperty("id").GetGuid();
        response.Headers.Location!.ToString().ShouldBe(UnitPath(id));
        created.GetProperty("institutionId").GetGuid().ShouldBe(id);
        created.GetProperty("active").GetBoolean().ShouldBeTrue();
        created.GetProperty("sector").GetString().ShouldBe("public");
        created.GetProperty("parentId").ValueKind.ShouldBe(JsonValueKind.Null);

        using var anonymous = api.CreateClient();
        var listed = await GetAsync(anonymous, PublicInstitutions + "?type=university");
        listed.EnumerateArray().Select(unit => unit.GetProperty("id").GetGuid()).ShouldContain(id);

        // Paramétrage par défaut (Sécurité §4).
        var settings = await GetAsync(national.Client, SettingsPath(id));
        var level = settings.GetProperty("validationLevels").EnumerateArray().ShouldHaveSingleItem();
        level.GetProperty("kind").GetString().ShouldBe("validator");
        level.GetProperty("order").GetInt32().ShouldBe(1);
        var policy = settings.GetProperty("defaultAccessPolicy");
        policy.GetProperty("viewLevel").GetString().ShouldBe("authenticated");
        policy.GetProperty("downloadLevel").GetString().ShouldBe("authenticated");
        policy.GetProperty("recordVisibility").GetString().ShouldBe("public");
        settings.GetProperty("emailDomains").EnumerateArray().ShouldHaveSingleItem().GetString().ShouldBe(domain);

        var published = (await api.EventsOfAsync(id, 1)).ShouldHaveSingleItem();
        published.GetProperty("eventName").GetString().ShouldBe("organization.unit-created.v1");
        published.GetProperty("scopeUnitId").GetGuid().ShouldBe(id);
        published.GetProperty("actorUserId").GetGuid().ShouldBe(national.UserId);
        var payload = published.GetProperty("payload");
        payload.GetProperty("type").GetString().ShouldBe("university");
        payload.GetProperty("institutionId").GetGuid().ShouldBe(id);

        (await api.AuditCountAsync("organization.create-institution", id, "success")).ShouldBe(1);
    }

    [Fact]
    public async Task US001_Duplicate_acronym_is_refused()
    {
        var national = await api.NationalAsync();
        var acronym = "S" + Guid.NewGuid().ToString("N")[..10];
        var name = Unique("Université");

        (await CreateAsync(national, name, acronym)).StatusCode.ShouldBe(HttpStatusCode.Created);

        foreach (var (otherName, otherAcronym) in new[]
        {
            (Unique("Université"), acronym),
            (Unique("Université"), acronym.ToLowerInvariant()),
            (name.ToUpperInvariant(), Unique("S")),
        })
        {
            using var refused = await CreateAsync(national, otherName, otherAcronym);
            await ShouldBeProblemAsync(refused, HttpStatusCode.Conflict, "organization.duplicate");
        }

        var shared = "C" + Guid.NewGuid().ToString("N")[..10];
        var responses = await Task.WhenAll(
            CreateAsync(national, Unique("Université"), shared), CreateAsync(national, Unique("Université"), shared));

        responses.Select(r => r.StatusCode).ShouldBe([HttpStatusCode.Created, HttpStatusCode.Conflict], ignoreOrder: true);
        await ShouldBeProblemAsync(
            responses.Single(r => r.StatusCode == HttpStatusCode.Conflict), HttpStatusCode.Conflict, "organization.duplicate");
        (await api.ScalarAsync("SELECT count(*) FROM organization.unit WHERE acronym = $1", shared)).ShouldBe(1);
    }

    [Fact]
    public async Task US001_Institution_admin_cannot_create_an_institution()
    {
        var national = await api.NationalAsync();
        var admin = await api.AdminOfAsync(await InstitutionAsync(national.Client));
        var name = Unique("Université");

        using var response = await CreateAsync(admin, name, Unique("S"));

        await ShouldBeProblemAsync(response, HttpStatusCode.Forbidden, "access.denied");
        (await api.ScalarAsync("SELECT count(*) FROM organization.unit WHERE name = $1", name)).ShouldBe(0);
    }

    [Fact]
    public async Task Invalid_institution_is_refused_field_by_field()
    {
        var national = await api.NationalAsync();

        using var response = await national.Client.PostAsJsonAsync(
            Institutions,
            new { type = "ufr", sector = "other", website = "ftp://uao.example", emailDomains = InvalidDomains },
            Ct);

        var errors = (await ShouldBeProblemAsync(response, HttpStatusCode.UnprocessableEntity, "validation.failed"))
            .GetProperty("errors");
        errors.EnumerateObject().Select(field => field.Name)
            .ShouldBe(["type", "sector", "website", "emailDomains"], ignoreOrder: true);

        using var tooLong = await CreateAsync(national, new string('n', 301), new string('s', 31));
        errors = (await ShouldBeProblemAsync(tooLong, HttpStatusCode.UnprocessableEntity, "validation.failed"))
            .GetProperty("errors");
        errors.EnumerateObject().Select(field => field.Name).ShouldBe(["name", "acronym"], ignoreOrder: true);
    }

    [Fact]
    public async Task Root_institution_is_modified_by_the_national_administration_only()
    {
        var national = await api.NationalAsync();
        var id = await InstitutionAsync(national.Client);
        var admin = await api.AdminOfAsync(id);

        using var refused = await PatchUnitAsync(admin.Client, id, new { city = "Abidjan" });
        await ShouldBeProblemAsync(refused, HttpStatusCode.Forbidden, "access.denied");
        (await api.AuditCountAsync("organization.update-unit", id, "denied")).ShouldBe(1);

        using var accepted = await PatchUnitAsync(
            national.Client, id, new { city = "Abidjan", website = "https://univ.example" });
        var body = await ShouldBeAsync(accepted, HttpStatusCode.OK);
        body.GetProperty("city").GetString().ShouldBe("Abidjan");
        accepted.Headers.ETag.ShouldNotBeNull();

        // Ville et site : ni motif, ni historique, ni événement (catalogue §4.1).
        (await GetAsync(national.Client, UnitPath(id) + "/history")).GetArrayLength().ShouldBe(0);
        using var renamed = await PatchUnitAsync(
            national.Client, id, new { name = Unique("Université"), changeReason = "Décret" });
        renamed.StatusCode.ShouldBe(HttpStatusCode.OK);
        var events = await api.EventsOfAsync(id, 2);
        events.Select(e => e.GetProperty("eventName").GetString())
            .ShouldBe(["organization.unit-created.v1", "organization.unit-updated.v1"]);
        // Un événement pour la ville et le site porterait une liste de changements vide.
        events[1].GetProperty("payload").GetProperty("changes").EnumerateArray().ShouldHaveSingleItem().GetString().ShouldBe("name");
    }

    private static Task<HttpResponseMessage> CreateAsync(Actor actor, string name, string acronym) =>
        actor.Client.PostAsJsonAsync(Institutions, new { name, acronym, type = "university", sector = "public" }, Ct);
}
