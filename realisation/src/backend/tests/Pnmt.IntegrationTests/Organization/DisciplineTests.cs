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
public sealed class DisciplineTests(OrganizationApiFixture api) : IClassFixture<OrganizationApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task US016_Inactive_discipline_is_not_offered()
    {
        var national = await api.NationalAsync();
        var domain = await CreateAsync(national, Code(), "Sciences");
        var code = Code();
        var discipline = await CreateAsync(national, code, "Mathématiques", domain);

        using var deactivated = await national.Client.PatchAsJsonAsync(
            $"{Disciplines}/{discipline}", new { code, label = "Mathématiques", active = false }, Ct);

        var body = await ShouldBeAsync(deactivated, HttpStatusCode.OK);
        body.GetProperty("active").GetBoolean().ShouldBeFalse();
        // parentId absent : conservé.
        body.GetProperty("parentId").GetGuid().ShouldBe(domain);
        using var anonymous = api.CreateClient();
        var offered = await GetAsync(anonymous, PublicDisciplines);
        offered.EnumerateArray().Select(d => d.GetProperty("id").GetGuid()).ShouldNotContain(discipline);
        offered.EnumerateArray().Select(d => d.GetProperty("id").GetGuid()).ShouldContain(domain);
        var all = await GetAsync(national.Client, PublicDisciplines);
        all.EnumerateArray().Single(d => d.GetProperty("id").GetGuid() == discipline)
            .GetProperty("active").GetBoolean().ShouldBeFalse();
        (await api.AuditCountAsync("organization.update-discipline", discipline, "success")).ShouldBe(1);

        // parentId nul : détachée ; active absent : conservé.
        using var detached = await national.Client.PatchAsJsonAsync(
            $"{Disciplines}/{discipline}", new { code, label = "Mathématiques", parentId = (Guid?)null }, Ct);
        body = await ShouldBeAsync(detached, HttpStatusCode.OK);
        body.GetProperty("parentId").ValueKind.ShouldBe(JsonValueKind.Null);
        body.GetProperty("active").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task US016_Duplicate_code_is_refused()
    {
        var national = await api.NationalAsync();
        var code = Code();
        await CreateAsync(national, code, "Droit");
        var other = Code();
        var second = await CreateAsync(national, other, "Économie");

        using var created = await national.Client.PostAsJsonAsync(
            Disciplines, new { code = code.ToUpperInvariant(), label = "Autre" }, Ct);
        await ShouldBeProblemAsync(created, HttpStatusCode.Conflict, "discipline.duplicate-code");
        using var updated = await national.Client.PatchAsJsonAsync(
            $"{Disciplines}/{second}", new { code, label = "Économie" }, Ct);
        await ShouldBeProblemAsync(updated, HttpStatusCode.Conflict, "discipline.duplicate-code");
    }

    [Fact]
    public async Task US016_Institution_admin_cannot_edit_disciplines()
    {
        var national = await api.NationalAsync();
        var code = Code();
        var discipline = await CreateAsync(national, code, "Histoire");
        var admin = await api.AdminOfAsync(await InstitutionAsync(national.Client));

        using var created = await admin.Client.PostAsJsonAsync(Disciplines, new { code = Code(), label = "x" }, Ct);
        await ShouldBeProblemAsync(created, HttpStatusCode.Forbidden, "access.denied");
        using var updated = await admin.Client.PatchAsJsonAsync($"{Disciplines}/{discipline}", new { code, label = "x" }, Ct);
        await ShouldBeProblemAsync(updated, HttpStatusCode.Forbidden, "access.denied");
        (await api.AuditCountAsync("organization.update-discipline", discipline, "denied")).ShouldBe(1);
    }

    [Fact]
    public async Task Cycle_unknown_parent_and_unknown_discipline_are_refused()
    {
        var national = await api.NationalAsync();
        var code = Code();
        var parent = await CreateAsync(national, code, "Parent");
        var child = await CreateAsync(national, Code(), "Enfant", parent);

        foreach (var target in new[] { parent, child, Guid.CreateVersion7() })
        {
            using var response = await national.Client.PatchAsJsonAsync(
                $"{Disciplines}/{parent}", new { code, label = "Parent", parentId = target }, Ct);
            var problem = await ShouldBeProblemAsync(response, HttpStatusCode.UnprocessableEntity, "validation.failed");
            problem.GetProperty("errors").TryGetProperty("parentId", out _).ShouldBeTrue();
        }

        using var unknown = await national.Client.PatchAsJsonAsync(
            $"{Disciplines}/{Guid.CreateVersion7()}", new { code = Code(), label = "x" }, Ct);
        await ShouldBeProblemAsync(unknown, HttpStatusCode.NotFound, "discipline.not-found");
    }

    private static string Code() => "c" + Guid.NewGuid().ToString("N")[..12];

    private static async Task<Guid> CreateAsync(Actor national, string code, string label, Guid? parentId = null)
    {
        using var response = await national.Client.PostAsJsonAsync(Disciplines, new { code, label, parentId }, Ct);
        return (await ShouldBeAsync(response, HttpStatusCode.Created)).GetProperty("id").GetGuid();
    }
}
