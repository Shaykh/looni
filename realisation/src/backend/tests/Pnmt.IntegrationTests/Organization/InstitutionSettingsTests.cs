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
public sealed class InstitutionSettingsTests(OrganizationApiFixture api) : IClassFixture<OrganizationApiFixture>
{
    private static readonly string[] ThreeLevels = ["supervisor_opinion", "validator", "validator"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task US005_Settings_without_validator_level_are_refused()
    {
        var (institution, admin) = await InstitutionWithAdminAsync();
        var (before, etag) = await ReadAsync(admin.Client, SettingsPath(institution));

        using var response = await PutAsync(
            admin.Client, institution, Body([new { order = 1, kind = "supervisor_opinion" }]), etag);

        var problem = await ShouldBeProblemAsync(response, HttpStatusCode.UnprocessableEntity, "validation.failed");
        problem.GetProperty("errors").TryGetProperty("validationLevels", out _).ShouldBeTrue();
        var (after, unchanged) = await ReadAsync(admin.Client, SettingsPath(institution));
        after.GetRawText().ShouldBe(before.GetRawText());
        unchanged.ShouldBe(etag);
    }

    [Fact]
    public async Task US005_Three_level_circuit_is_stored_in_order()
    {
        var (institution, admin) = await InstitutionWithAdminAsync();
        var department = await ChildAsync(admin.Client, await ChildAsync(admin.Client, institution, "ufr"), "department");
        var (_, etag) = await ReadAsync(admin.Client, SettingsPath(institution));

        using var response = await PutAsync(
            admin.Client,
            institution,
            Body(
            [
                new { order = 3, kind = "validator" },
                new { order = 1, kind = "supervisor_opinion" },
                new { order = 2, kind = "validator", unitId = department },
            ]),
            etag);

        await ShouldBeAsync(response, HttpStatusCode.OK);
        var (settings, saved) = await ReadAsync(admin.Client, SettingsPath(institution));
        saved.ShouldBe(response.Headers.ETag!.ToString());
        string.Equals(saved, etag, StringComparison.Ordinal).ShouldBeFalse();
        var levels = settings.GetProperty("validationLevels").EnumerateArray().ToArray();
        levels.Select(level => level.GetProperty("kind").GetString())
            .ShouldBe(ThreeLevels, StringComparer.Ordinal);
        levels[1].GetProperty("unitId").GetGuid().ShouldBe(department);
        (await api.AuditCountAsync("organization.update-settings", institution, "success")).ShouldBe(1);
    }

    [Fact]
    public async Task US005_Email_domain_of_another_institution_is_refused()
    {
        var national = await api.NationalAsync();
        var taken = UniqueDomain();
        await InstitutionAsync(national.Client, taken);
        var (institution, _) = await InstitutionWithAdminAsync();
        var (other, _) = await InstitutionWithAdminAsync();
        var (_, etag) = await ReadAsync(national.Client, SettingsPath(institution));
        var (_, otherEtag) = await ReadAsync(national.Client, SettingsPath(other));

        using var refused = await PutAsync(national.Client, institution, Body(domains: [taken.ToUpperInvariant()]), etag);
        await ShouldBeProblemAsync(refused, HttpStatusCode.Conflict, "organization.email-domain-taken");

        var free = UniqueDomain();
        var responses = await Task.WhenAll(
            PutAsync(national.Client, institution, Body(domains: [free]), etag),
            PutAsync(national.Client, other, Body(domains: [free]), otherEtag));

        responses.Select(r => r.StatusCode).ShouldBe([HttpStatusCode.OK, HttpStatusCode.Conflict], ignoreOrder: true);
        await ShouldBeProblemAsync(
            responses.Single(r => r.StatusCode == HttpStatusCode.Conflict),
            HttpStatusCode.Conflict,
            "organization.email-domain-taken");
        (await api.ScalarAsync("SELECT count(*) FROM organization.institution_email_domain WHERE domain = $1", free))
            .ShouldBe(1);
    }

    [Fact]
    public async Task Concurrent_update_is_refused()
    {
        var (institution, admin) = await InstitutionWithAdminAsync();
        var ufr = await ChildAsync(admin.Client, institution, "ufr");
        var (_, stale) = await ReadAsync(admin.Client, UnitPath(ufr));
        var rename = new { name = "Premier nom", changeReason = "x" };

        using var missing = await SendAsync(admin.Client, HttpMethod.Patch, UnitPath(ufr), rename, etag: null);
        await ShouldBeProblemAsync(missing, (HttpStatusCode)428, "concurrency.precondition-required");
        using var first = await SendAsync(admin.Client, HttpMethod.Patch, UnitPath(ufr), rename, stale);
        first.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ReadAsync(admin.Client, UnitPath(ufr))).ETag.ShouldBe(first.Headers.ETag!.ToString());
        using var outdated = await SendAsync(
            admin.Client, HttpMethod.Patch, UnitPath(ufr), new { name = "Second nom", changeReason = "x" }, stale);
        await ShouldBeProblemAsync(outdated, HttpStatusCode.PreconditionFailed, "concurrency.stale");

        var (_, settings) = await ReadAsync(admin.Client, SettingsPath(institution));
        using var missingSettings = await PutAsync(admin.Client, institution, Body(), etag: null);
        await ShouldBeProblemAsync(missingSettings, (HttpStatusCode)428, "concurrency.precondition-required");
        // Seuls les domaines changent : l'ETag change aussi.
        var national = await api.NationalAsync();
        using var domains = await PutAsync(national.Client, institution, Body(domains: [UniqueDomain()]), settings);
        domains.StatusCode.ShouldBe(HttpStatusCode.OK);
        string.Equals(domains.Headers.ETag!.ToString(), settings, StringComparison.Ordinal).ShouldBeFalse();
        using var outdatedSettings = await PutAsync(admin.Client, institution, Body(), settings);
        await ShouldBeProblemAsync(outdatedSettings, HttpStatusCode.PreconditionFailed, "concurrency.stale");
    }

    [Fact]
    public async Task Default_policy_is_checked()
    {
        var (institution, admin) = await InstitutionWithAdminAsync();
        var (_, etag) = await ReadAsync(admin.Client, SettingsPath(institution));

        using var looser = await PutAsync(
            admin.Client,
            institution,
            Body(policy: new { viewLevel = "institution", downloadLevel = "public", recordVisibility = "public" }),
            etag);
        await ShouldBeProblemAsync(looser, HttpStatusCode.UnprocessableEntity, "rights.download-less-restrictive");

        using var embargo = await PutAsync(
            admin.Client,
            institution,
            Body(policy: new
            {
                viewLevel = "public",
                downloadLevel = "public",
                recordVisibility = "public",
                embargo = new { endDate = "2030-01-01", reason = "patent" },
            }),
            etag);
        var problem = await ShouldBeProblemAsync(embargo, HttpStatusCode.UnprocessableEntity, "validation.failed");
        problem.GetProperty("errors").TryGetProperty("defaultAccessPolicy.embargo", out _).ShouldBeTrue();

        using var unknown = await PutAsync(
            admin.Client,
            institution,
            Body([new { order = 1, kind = "reviewer" }], policy: new { viewLevel = "all", downloadLevel = "none", recordVisibility = "public" }),
            etag);
        var errors = (await ShouldBeProblemAsync(unknown, HttpStatusCode.UnprocessableEntity, "validation.failed"))
            .GetProperty("errors");
        errors.EnumerateObject().Select(field => field.Name)
            .ShouldBe(["validationLevels", "defaultAccessPolicy.viewLevel"], ignoreOrder: true);
    }

    [Fact]
    public async Task Settings_of_a_sub_unit_do_not_exist()
    {
        var (institution, admin) = await InstitutionWithAdminAsync();
        var ufr = await ChildAsync(admin.Client, institution, "ufr");

        using var response = await admin.Client.GetAsync(new Uri(SettingsPath(ufr), UriKind.Relative), Ct);

        await ShouldBeProblemAsync(response, HttpStatusCode.NotFound, "organization.not-found");
    }

    [Fact]
    public async Task US005_Email_domains_are_changed_by_national_admins_only()
    {
        var national = await api.NationalAsync();
        var first = UniqueDomain();
        var second = UniqueDomain();
        var institution = await InstitutionAsync(national.Client, first, second);
        var admin = await api.AdminOfAsync(institution);
        var path = SettingsPath(institution);
        var (before, etag) = await ReadAsync(admin.Client, path);
        object[] twoLevels = [new { order = 1, kind = "supervisor_opinion" }, new { order = 2, kind = "validator" }];

        foreach (var domains in new[] { new[] { first }, [first, second, UniqueDomain()], [] })
        {
            using var refused = await PutAsync(admin.Client, institution, Body(twoLevels, domains), etag);
            await ShouldBeProblemAsync(refused, HttpStatusCode.Forbidden, "access.denied");
        }

        var (untouched, unchanged) = await ReadAsync(admin.Client, path);
        untouched.GetRawText().ShouldBe(before.GetRawText());
        unchanged.ShouldBe(etag);
        (await api.AuditCountAsync("organization.update-settings", institution, "denied")).ShouldBe(3);

        // Même liste, écrite autrement ; puis liste absente : le reste du paramétrage est enregistré.
        using var same = await PutAsync(
            admin.Client, institution, Body(twoLevels, ["@" + second.ToUpperInvariant(), first]), etag);
        await ShouldBeAsync(same, HttpStatusCode.OK);
        using var absent = await PutAsync(
            admin.Client,
            institution,
            new
            {
                validationLevels = new[] { new { order = 1, kind = "validator" } },
                defaultAccessPolicy = new { viewLevel = "public", downloadLevel = "public", recordVisibility = "public" },
            },
            same.Headers.ETag!.ToString());
        Domains(await ShouldBeAsync(absent, HttpStatusCode.OK)).ShouldBe([first, second], ignoreOrder: true);

        using var removed = await PutAsync(national.Client, institution, Body(), absent.Headers.ETag!.ToString());
        Domains(await ShouldBeAsync(removed, HttpStatusCode.OK)).ShouldBeEmpty();
        (await api.ScalarAsync(
            "SELECT count(*) FROM organization.institution_email_domain WHERE institution_id = $1", institution))
            .ShouldBe(0);
    }

    private static string?[] Domains(JsonElement settings) =>
        [.. settings.GetProperty("emailDomains").EnumerateArray().Select(domain => domain.GetString())];

    private static object Body(object[]? levels = null, string[]? domains = null, object? policy = null) => new
    {
        validationLevels = levels ?? [new { order = 1, kind = "validator" }],
        defaultAccessPolicy = policy
            ?? new { viewLevel = "authenticated", downloadLevel = "authenticated", recordVisibility = "public" },
        emailDomains = domains ?? [],
    };

    private static Task<HttpResponseMessage> PutAsync(HttpClient client, Guid institution, object body, string? etag) =>
        SendAsync(client, HttpMethod.Put, SettingsPath(institution), body, etag);

    private async Task<(Guid Institution, Actor Admin)> InstitutionWithAdminAsync()
    {
        var national = await api.NationalAsync();
        var institution = await InstitutionAsync(national.Client);
        return (institution, await api.AdminOfAsync(institution));
    }
}
