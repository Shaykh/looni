using System.Net.Http.Json;
using System.Text.Json;
using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

using static Pnmt.IntegrationTests.Access.AccessApiFixture;

namespace Pnmt.IntegrationTests.Access;

/// <summary>Demandes, décisions, modification et révocation des affiliations (US-011, US-012).</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class AffiliationTests(AccessApiFixture api) : IClassFixture<AccessApiFixture>
{
    private const string AffiliationCount = "SELECT count(*) FROM access.affiliation WHERE user_id = @user";

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task US011_Request_is_pending_and_admins_are_notified()
    {
        var institution = await api.InstitutionAsync();
        using var researcher = await api.ReaderAsync();

        using var response = await RequestAsync(researcher, institution.Id, "researcher", comment: "Commentaire libre");

        var request = await ReadAsync(response, 201);
        var id = request.GetProperty("id").GetGuid();
        request.GetProperty("status").GetString().ShouldBe("pending");
        request.GetProperty("affiliationStatus").GetString().ShouldBe("researcher");
        request.GetProperty("userId").GetGuid().ShouldBe(researcher.UserId);
        request.GetProperty("institutionName").GetString().ShouldStartWith("Université");
        // L'événement déclenche la notification des administrateurs (envoi : Task 12).
        api.Events.Of<AffiliationRequestedV1>().ShouldContain(
            new AffiliationRequestedV1(id, researcher.UserId, institution.Id, "researcher"));
        await api.ShouldBeAuditedAsync("access.request-affiliation", "success", researcher.UserId);
        (await api.ScalarAsync(
            "SELECT count(*) FROM audit.audit_entry WHERE resource_id = @id AND scope_unit_id = @unit AND after::text LIKE '%Commentaire%'",
            ("id", id), ("unit", institution.Id))).ShouldBe(0);
    }

    [Fact]
    public async Task US011_Second_pending_request_is_refused()
    {
        var first = await api.InstitutionAsync();
        var second = await api.InstitutionAsync();
        using var user = await api.ReaderAsync();
        using var accepted = await RequestAsync(user, first.Id);
        await ReadAsync(accepted, 201);

        using var again = await RequestAsync(user, first.Id);
        await ReadAsync(again, 409, "affiliation.request-pending");

        var simultaneous = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => RequestAsync(user, second.Id)));

        simultaneous.Count(r => (int)r.StatusCode == 201).ShouldBe(1);
        foreach (var refused in simultaneous.Where(r => (int)r.StatusCode != 201))
        {
            await ReadAsync(refused, 409, "affiliation.request-pending");
        }

        (await api.ScalarAsync(
            "SELECT count(*) FROM access.affiliation_request WHERE user_id = @user", ("user", user.UserId))).ShouldBe(2);
    }

    [Fact]
    public async Task US011_Unknown_inactive_or_non_root_institution_and_bad_values_are_refused()
    {
        var institution = await api.InstitutionAsync();
        var inactive = await api.InstitutionAsync();
        await api.SqlAsync($"UPDATE organization.unit SET active = false WHERE id = '{inactive.Id}'");
        using var user = await api.ReaderAsync();

        foreach (var target in new[] { Guid.NewGuid(), inactive.Id, institution.Ufr })
        {
            using var response = await RequestAsync(user, target);
            var problem = await ReadAsync(response, 422, "validation.failed");
            problem.GetProperty("errors").TryGetProperty("institutionId", out _).ShouldBeTrue();
        }

        using var status = await RequestAsync(user, institution.Id, "professor");
        using var number = await RequestAsync(user, institution.Id, studentNumber: new string('1', 51));
        await ReadAsync(status, 422, "validation.failed");
        await ReadAsync(number, 422, "validation.failed");
    }

    [Fact]
    public async Task US012_Approval_grants_the_affiliation()
    {
        var institution = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var user = await api.ReaderAsync();
        var id = await SubmitAsync(user, institution.Id, "staff");
        (await ProfileAsync(user)).GetProperty("affiliations").GetArrayLength().ShouldBe(0);

        using var response = await DecideAsync(admin, id, new { decision = "approve", endDate = Today.AddYears(2) });

        var decided = await ReadAsync(response, 200);
        decided.GetProperty("status").GetString().ShouldBe("approved");
        decided.GetProperty("endDate").GetString().ShouldBe(Iso(Today.AddYears(2)));
        decided.GetProperty("decidedAt").ValueKind.ShouldBe(JsonValueKind.String);
        var affiliation = (await ProfileAsync(user)).GetProperty("affiliations").EnumerateArray().ShouldHaveSingleItem();
        affiliation.GetProperty("institutionId").GetGuid().ShouldBe(institution.Id);
        affiliation.GetProperty("status").GetString().ShouldBe("staff");
        affiliation.GetProperty("source").GetString().ShouldBe("manual");
        affiliation.GetProperty("endDate").GetString().ShouldBe(Iso(Today.AddYears(2)));
        api.Events.Of<AffiliationRequestDecidedV1>().ShouldContain(
            new AffiliationRequestDecidedV1(id, user.UserId, institution.Id, "approved"));
        api.Events.Of<AffiliationChangedV1>().ShouldContain(
            new AffiliationChangedV1(user.UserId, institution.Id, "granted", "manual"));
        await api.ShouldBeAuditedAsync("access.decide-affiliation-request", "success", admin.UserId);
    }

    [Fact]
    public async Task US012_Approval_requires_a_valid_end_date()
    {
        var institution = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var user = await api.ReaderAsync();
        var id = await SubmitAsync(user, institution.Id);

        foreach (var endDate in new DateOnly?[] { null, Today.AddDays(-1), Today, Today.AddYears(5).AddDays(1) })
        {
            using var response = await DecideAsync(admin, id, new { decision = "approve", endDate });
            await ReadAsync(response, 422, "validation.failed");
        }

        using var unknown = await DecideAsync(admin, id, new { decision = "maybe" });
        await ReadAsync(unknown, 422, "validation.failed");
        (await api.ScalarAsync(
            "SELECT count(*) FROM access.affiliation_request WHERE id = @id AND status = 'pending'", ("id", id))).ShouldBe(1);
        (await api.ScalarAsync(AffiliationCount, ("user", user.UserId))).ShouldBe(0);

        using var limit = await DecideAsync(admin, id, new { decision = "approve", endDate = Today.AddYears(5) });
        await ReadAsync(limit, 200);
    }

    [Fact]
    public async Task US012_Rejection_requires_a_reason()
    {
        const string Reason = "Justificatif absent du dossier";
        var institution = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var user = await api.ReaderAsync();
        var id = await SubmitAsync(user, institution.Id);

        using var missing = await DecideAsync(admin, id, new { decision = "reject" });
        using var blank = await DecideAsync(admin, id, new { decision = "reject", reason = "  " });
        await ReadAsync(missing, 422, "validation.failed");
        await ReadAsync(blank, 422, "validation.failed");

        using var response = await DecideAsync(admin, id, new { decision = "reject", reason = Reason });

        var decided = await ReadAsync(response, 200);
        decided.GetProperty("status").GetString().ShouldBe("rejected");
        decided.GetProperty("reason").GetString().ShouldBe(Reason);
        decided.GetProperty("endDate").ValueKind.ShouldBe(JsonValueKind.Null);
        (await api.ScalarAsync(AffiliationCount, ("user", user.UserId))).ShouldBe(0);
        var mine = (await ProfileAsync(user)).GetProperty("affiliationRequests").EnumerateArray().ShouldHaveSingleItem();
        mine.GetProperty("reason").GetString().ShouldBe(Reason);
        api.Events.Of<AffiliationRequestDecidedV1>().ShouldContain(
            new AffiliationRequestDecidedV1(id, user.UserId, institution.Id, "rejected"));
        api.Events.Of<AffiliationChangedV1>().ShouldNotContain(e => e.UserId == user.UserId);
        await api.ShouldBeAuditedAsync("access.decide-affiliation-request", "success", admin.UserId);
        (await api.ScalarAsync(
            "SELECT count(*) FROM audit.audit_entry WHERE coalesce(before::text, '') || coalesce(after::text, '') LIKE '%Justificatif%'"))
            .ShouldBe(0);

        // La demande traitée ne bloque pas une nouvelle demande, et ne se décide qu'une fois.
        using var again = await DecideAsync(admin, id, new { decision = "approve", endDate = Today.AddYears(1) });
        await ReadAsync(again, 409, "affiliation.request-already-decided");
        await SubmitAsync(user, institution.Id);
    }

    [Fact]
    public async Task US012_Only_one_of_two_simultaneous_decisions_succeeds()
    {
        var institution = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var other = await api.InstitutionAdminAsync(institution);

        for (var round = 0; round < 6; round++)
        {
            using var user = await api.ReaderAsync();
            var id = await SubmitAsync(user, institution.Id);

            var responses = await Task.WhenAll(
                DecideAsync(admin, id, new { decision = "approve", endDate = Today.AddYears(1) }),
                DecideAsync(other, id, new { decision = "reject", reason = "Motif" }),
                DecideAsync(other, id, new { decision = "approve", endDate = Today.AddYears(1) }));

            responses.Count(r => (int)r.StatusCode == 200).ShouldBe(1);
            foreach (var refused in responses.Where(r => (int)r.StatusCode != 200))
            {
                await ReadAsync(refused, 409, "affiliation.request-already-decided");
            }

            api.Events.Of<AffiliationRequestDecidedV1>().Count(e => e.RequestId == id).ShouldBe(1);
            (await api.ScalarAsync(AffiliationCount, ("user", user.UserId))).ShouldBeLessThanOrEqualTo(1);
        }
    }

    [Fact]
    public async Task US012_Request_of_another_institution_is_out_of_scope()
    {
        var mine = await api.InstitutionAsync();
        var theirs = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(theirs);
        using var user = await api.ReaderAsync();
        var id = await SubmitAsync(user, mine.Id);

        using var decision = await DecideAsync(admin, id, new { decision = "approve", endDate = Today.AddYears(1) });
        await ReadAsync(decision, 403, "access.out-of-scope");
        (await ListAsync(admin)).ShouldNotContain(r => r.GetProperty("id").GetGuid() == id);

        using var unknown = await DecideAsync(admin, Guid.NewGuid(), new { decision = "reject", reason = "Motif" });
        await ReadAsync(unknown, 404, "affiliation.request-not-found");
        using var reader = await DecideAsync(user, id, new { decision = "reject", reason = "Motif" });
        await ReadAsync(reader, 403, "access.denied");
        using var listed = await user.Client.GetAsync(Requests, Ct);
        await ReadAsync(listed, 403, "access.denied");
        await api.ShouldBeAuditedAsync("access.decide-affiliation-request", "denied", admin.UserId);
        await api.ShouldBeAuditedAsync("access.decide-affiliation-request", "denied", user.UserId);
    }

    [Fact]
    public async Task US012_List_is_filtered_by_status_and_paged()
    {
        var institution = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var first = await api.ReaderAsync();
        using var second = await api.ReaderAsync();
        var older = await SubmitAsync(first, institution.Id);
        var newer = await SubmitAsync(second, institution.Id);

        (await ListAsync(admin)).Select(r => r.GetProperty("id").GetGuid()).ShouldBe([older, newer]);
        var page = await GetAsync(admin, $"{Requests}?page=2&pageSize=1");
        page.GetProperty("totalItems").GetInt32().ShouldBe(2);
        page.GetProperty("items").EnumerateArray().ShouldHaveSingleItem().GetProperty("id").GetGuid().ShouldBe(newer);
        (await ListAsync(admin, "approved")).ShouldBeEmpty();
        (await ListAsync(admin, "unknown")).ShouldBeEmpty();
    }

    [Fact]
    public async Task US011_Student_number_is_restricted_and_encrypted()
    {
        const string Number = "CI-2026-0042137";
        var institution = await api.InstitutionAsync();
        var other = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var foreignAdmin = await api.InstitutionAdminAsync(other);
        using var national = await api.NationalAsync();
        using var user = await api.ReaderAsync();

        using var created = await RequestAsync(user, institution.Id, studentNumber: Number);
        var request = await ReadAsync(created, 201);
        var id = request.GetProperty("id").GetGuid();

        // RG-039 : le demandeur ne le relit pas, ni à la création ni dans son profil.
        request.TryGetProperty("studentNumber", out _).ShouldBeFalse();
        (await ProfileAsync(user)).GetRawText().ShouldNotContain(Number);
        (await FindAsync(admin, id)).GetProperty("studentNumber").GetString().ShouldBe(Number);
        (await FindAsync(national, id)).TryGetProperty("studentNumber", out _).ShouldBeFalse();
        (await ListAsync(foreignAdmin)).ShouldNotContain(r => r.GetProperty("id").GetGuid() == id);

        (await api.ScalarAsync(
            "SELECT count(*) FROM access.affiliation_request WHERE id = @id AND position(convert_to(@number, 'UTF8') in student_number) = 0 AND octet_length(student_number) > 30",
            ("id", id), ("number", Number))).ShouldBe(1);

        using var denied = await DecideAsync(national, id, new { decision = "approve", endDate = Today.AddYears(1) });
        (await ReadAsync(denied, 200)).TryGetProperty("studentNumber", out _).ShouldBeFalse();
        await api.ShouldBeAuditedAsync("access.decide-affiliation-request", "success", national.UserId);
        api.Events.Payloads.Select(p => JsonSerializer.Serialize(p, p.GetType())).ShouldNotContain(p => p.Contains(Number));
        (await api.ScalarAsync(
            "SELECT count(*) FROM audit.audit_entry WHERE coalesce(before::text, '') || coalesce(after::text, '') LIKE '%0042137%'"))
            .ShouldBe(0);
    }

    [Fact]
    public async Task US012_Affiliation_is_updated_and_revoked()
    {
        var institution = await api.InstitutionAsync();
        var domain = await api.DeclareDomainAsync(institution.Id);
        var subject = Guid.NewGuid().ToString();
        var email = $"{Guid.NewGuid():N}@{domain}";
        using var admin = await api.InstitutionAdminAsync(institution);
        using var holder = api.SignIn(subject, email, DateTimeOffset.UtcNow.AddHours(-2));
        var profile = await GetAsync(holder, Me);
        var userId = profile.GetProperty("id").GetGuid();
        var affiliation = profile.GetProperty("affiliations")[0].GetProperty("id").GetGuid();

        using var updated = await UpdateAffiliationAsync(
            admin, userId, affiliation, new { status = "staff", reason = "Personnel de l'établissement" });

        var body = await ReadAsync(updated, 200);
        body.GetProperty("status").GetString().ShouldBe("staff");
        body.GetProperty("source").GetString().ShouldBe("email_domain");
        api.Events.Of<AffiliationChangedV1>().ShouldContain(
            new AffiliationChangedV1(userId, institution.Id, "updated", "email_domain"));

        // Nouvelle authentification : le statut choisi par l'administrateur est conservé.
        using var later = api.SignIn(subject, email, DateTimeOffset.UtcNow.AddHours(-1));
        (await GetAsync(later, Me)).GetProperty("affiliations")[0].GetProperty("status").GetString().ShouldBe("staff");

        using var revoked = await UpdateAffiliationAsync(admin, userId, affiliation, new { revoked = true, reason = "Départ" });
        await ReadAsync(revoked, 200);
        api.Events.Of<AffiliationChangedV1>().ShouldContain(
            new AffiliationChangedV1(userId, institution.Id, "revoked", "email_domain"));
        (await GetAsync(later, Me)).GetProperty("affiliations").GetArrayLength().ShouldBe(0);

        using var again = api.SignIn(subject, email);
        (await GetAsync(again, Me)).GetProperty("affiliations").GetArrayLength().ShouldBe(0);
        (await api.ScalarAsync(AffiliationCount, ("user", userId))).ShouldBe(1);

        using var gone = await UpdateAffiliationAsync(admin, userId, affiliation, new { status = "alumni", reason = "Motif" });
        await ReadAsync(gone, 404, "affiliation.not-found");
        await api.ShouldBeAuditedAsync("access.update-affiliation", "success", admin.UserId, count: 2);
    }

    [Fact]
    public async Task US012_Update_is_scoped_and_validated()
    {
        var institution = await api.InstitutionAsync();
        var other = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var foreignAdmin = await api.InstitutionAdminAsync(other);
        using var user = await api.ReaderAsync();
        var id = await SubmitAsync(user, institution.Id);
        using var approved = await DecideAsync(admin, id, new { decision = "approve", endDate = Today.AddYears(1) });
        await ReadAsync(approved, 200);
        var affiliation = (await ProfileAsync(user)).GetProperty("affiliations")[0].GetProperty("id").GetGuid();

        using var foreign = await UpdateAffiliationAsync(foreignAdmin, user.UserId, affiliation, new { revoked = true, reason = "Motif" });
        await ReadAsync(foreign, 403, "access.out-of-scope");
        using var wrongUser = await UpdateAffiliationAsync(admin, admin.UserId, affiliation, new { revoked = true, reason = "Motif" });
        await ReadAsync(wrongUser, 404, "affiliation.not-found");
        foreach (var body in new object[]
        {
            new { revoked = true },
            new { endDate = Today.AddDays(-1), reason = "Motif" },
            new { endDate = Today.AddYears(5).AddDays(1), reason = "Motif" },
            new { status = "professor", reason = "Motif" },
        })
        {
            using var invalid = await UpdateAffiliationAsync(admin, user.UserId, affiliation, body);
            await ReadAsync(invalid, 422, "validation.failed");
        }

        using var shortened = await UpdateAffiliationAsync(admin, user.UserId, affiliation, new { endDate = Today, reason = "Fin" });
        (await ReadAsync(shortened, 200)).GetProperty("endDate").GetString().ShouldBe(Iso(Today));
        await api.ShouldBeAuditedAsync("access.update-affiliation", "denied", foreignAdmin.UserId);
    }

    [Fact]
    public async Task RG035_Nobody_decides_or_changes_their_own_affiliation()
    {
        var institution = await api.InstitutionAsync();
        using var national = await api.ActorAsync(
            new SubjectAssignment(Role.NationalAdmin, ScopeUnitId: null),
            new SubjectAssignment(Role.Reader, ScopeUnitId: null));
        using var own = await api.ActorAsync(
            new SubjectAssignment(Role.InstitutionAdmin, institution.Id),
            new SubjectAssignment(Role.Reader, ScopeUnitId: null));
        using var colleague = await api.InstitutionAdminAsync(institution);
        var decision = new { decision = "approve", endDate = Today.AddYears(1) };

        foreach (var holder in new[] { national, own })
        {
            var id = await SubmitAsync(holder, institution.Id);
            using var self = await DecideAsync(holder, id, decision);
            await ReadAsync(self, 403, "user.self-change-forbidden");
            using var decided = await DecideAsync(colleague, id, decision);
            await ReadAsync(decided, 200);
            var affiliation = (await ProfileAsync(holder)).GetProperty("affiliations").EnumerateArray()
                .Single(a => a.TryGetProperty("id", out _)).GetProperty("id").GetGuid();

            using var changed = await UpdateAffiliationAsync(
                holder, holder.UserId, affiliation, new { endDate = Today.AddYears(5), reason = "Motif" });
            using var revoked = await UpdateAffiliationAsync(
                holder, holder.UserId, affiliation, new { revoked = true, reason = "Motif" });
            await ReadAsync(changed, 403, "user.self-change-forbidden");
            await ReadAsync(revoked, 403, "user.self-change-forbidden");
            using var byColleague = await UpdateAffiliationAsync(
                colleague, holder.UserId, affiliation, new { status = "staff", reason = "Motif" });
            await ReadAsync(byColleague, 200);
            await api.ShouldBeAuditedAsync("access.decide-affiliation-request", "denied", holder.UserId);
            await api.ShouldBeAuditedAsync("access.update-affiliation", "denied", holder.UserId, count: 2);
        }
    }

    [Fact]
    public async Task RG035_An_end_date_brought_forward_is_not_renewed()
    {
        var institution = await api.InstitutionAsync();
        var domain = await api.DeclareDomainAsync(institution.Id);
        var subject = Guid.NewGuid().ToString();
        var email = $"{Guid.NewGuid():N}@{domain}";
        using var admin = await api.InstitutionAdminAsync(institution);
        using var first = api.SignIn(subject, email, DateTimeOffset.UtcNow.AddHours(-3));
        var profile = await GetAsync(first, Me);
        var userId = profile.GetProperty("id").GetGuid();
        var affiliation = profile.GetProperty("affiliations")[0];
        var affiliationId = affiliation.GetProperty("id").GetGuid();
        var automatic = affiliation.GetProperty("endDate").GetString();

        using var advanced = await UpdateAffiliationAsync(
            admin, userId, affiliationId, new { endDate = Today.AddDays(1), reason = "Fin de cursus" });
        await ReadAsync(advanced, 200);
        using var next = api.SignIn(subject, email, DateTimeOffset.UtcNow.AddHours(-2));
        (await GetAsync(next, Me)).GetProperty("affiliations")[0].GetProperty("endDate").GetString()
            .ShouldBe(Iso(Today.AddDays(1)));

        using var postponed = await UpdateAffiliationAsync(
            admin, userId, affiliationId, new { endDate = Today.AddDays(2), reason = "Prolongation" });
        await ReadAsync(postponed, 200);
        using var later = api.SignIn(subject, email, DateTimeOffset.UtcNow.AddHours(-1));
        (await GetAsync(later, Me)).GetProperty("affiliations")[0].GetProperty("endDate").GetString()
            .ShouldBe(automatic);
    }

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static Task<HttpResponseMessage> RequestAsync(
        Actor actor, Guid institutionId, string status = "student", string? studentNumber = null, string? comment = null) =>
        actor.Client.PostAsJsonAsync(MyRequests, new { institutionId, status, studentNumber, comment }, Ct);

    private static async Task<Guid> SubmitAsync(Actor actor, Guid institutionId, string status = "student")
    {
        using var response = await RequestAsync(actor, institutionId, status);
        return (await ReadAsync(response, 201)).GetProperty("id").GetGuid();
    }

    private static Task<HttpResponseMessage> DecideAsync(Actor actor, Guid requestId, object body) =>
        actor.Client.PostAsJsonAsync($"{Requests}/{requestId}/decision", body, Ct);

    private static Task<HttpResponseMessage> UpdateAffiliationAsync(Actor actor, Guid userId, Guid affiliationId, object body) =>
        actor.Client.PatchAsJsonAsync($"{Users}/{userId}/affiliations/{affiliationId}", body, Ct);

    private static async Task<JsonElement> GetAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path, Ct);
        return await ReadAsync(response, 200);
    }

    private static Task<JsonElement> GetAsync(Actor actor, string path) => GetAsync(actor.Client, path);

    private static Task<JsonElement> ProfileAsync(Actor actor) => GetAsync(actor, Me);

    private static async Task<IReadOnlyList<JsonElement>> ListAsync(Actor actor, string status = "pending") =>
        [.. (await GetAsync(actor, $"{Requests}?status={status}&pageSize=100")).GetProperty("items").EnumerateArray()];

    private static async Task<JsonElement> FindAsync(Actor actor, Guid requestId) =>
        (await ListAsync(actor)).Single(r => r.GetProperty("id").GetGuid() == requestId);
}
