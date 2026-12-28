using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Pnmt.Access.Application.Identity;
using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Infrastructure.Common.Identity;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;
using Wolverine;

using static Pnmt.IntegrationTests.Access.AccessApiFixture;

namespace Pnmt.IntegrationTests.Access;

/// <summary>Comptes : création et compensation, lecture dans la portée, modification (US-006, US-007, US-014).</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class UsersTests(AccessApiFixture api) : IClassFixture<AccessApiFixture>
{
    private const string NoProfile = "SELECT count(*) FROM access.user_profile WHERE email = @email";

    [Fact]
    public async Task US006_Management_account_is_created_with_activation_email()
    {
        var institution = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        var email = NewEmail();
        var body = NewUser(email, Grant(Role.LibraryManager, institution.Id));

        using var response = await admin.Client.PostAsJsonAsync(Users, body, Ct);

        var user = await ReadAsync(response, 201);
        var userId = user.GetProperty("id").GetGuid();
        response.Headers.Location!.ToString().ShouldBe($"{Users}/{userId}");
        user.GetProperty("status").GetString().ShouldBe("active");
        // Le lecteur implicite n'a pas de portée : il n'est pas montré à un administrateur d'établissement.
        RolesOf(user).ShouldBe([Role.LibraryManager]);
        var account = await Poll.UntilNotNullAsync(() => Task.FromResult(
            api.Identity.ByEmail(email) is { Emails.IsEmpty: false } found ? found : null));
        account.Enabled.ShouldBeTrue();
        account.Roles.ShouldBe([Role.LibraryManager, Role.Reader]);
        account.Emails.ShouldHaveSingleItem().ShouldBe(
            [IdentityAction.VerifyEmail, IdentityAction.UpdatePassword, IdentityAction.ConfigureTotp]);
        var assigned = api.Events.Of<RoleAssignedV1>().Where(e => e.UserId == userId).ShouldHaveSingleItem();
        assigned.Role.ShouldBe(Role.LibraryManager);
        assigned.ScopeUnitId.ShouldBe(institution.Id);
        await api.ShouldBeAuditedAsync("access.create-user", "success", admin.UserId);
        (await api.ScalarAsync(
            "SELECT count(*) FROM audit.audit_entry WHERE action = 'access.create-user' AND after::text LIKE '%' || @email || '%'",
            ("email", email))).ShouldBe(0);

        using var again = await admin.Client.PostAsJsonAsync(Users, body, Ct);
        await ReadAsync(again, 409, "user.duplicate-email");
    }

    [Fact]
    public async Task US014_Provider_without_end_date_is_refused()
    {
        var institution = await api.InstitutionAsync();
        using var national = await api.NationalAsync();
        var email = NewEmail();
        var role = Grant(Role.DigitizationProvider, institution.Id);
        var end = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30);
        var calls = api.Identity.CreateCalls;

        using var withoutDate = await PostUserAsync(national, new
        {
            email,
            displayName = "Compte Fictif",
            providerCompany = "Atelier Fictif",
            roleAssignments = new[] { role },
        });
        using var withoutCompany = await PostUserAsync(national, new
        {
            email,
            displayName = "Compte Fictif",
            accountEndDate = end,
            roleAssignments = new[] { role },
        });

        (await ReadAsync(withoutDate, 422, "validation.failed"))
            .GetProperty("errors").TryGetProperty("accountEndDate", out _).ShouldBeTrue();
        (await ReadAsync(withoutCompany, 422, "validation.failed"))
            .GetProperty("errors").TryGetProperty("providerCompany", out _).ShouldBeTrue();
        api.Identity.CreateCalls.ShouldBe(calls);
        (await api.ScalarAsync(NoProfile, ("email", email))).ShouldBe(0);

        using var complete = await PostUserAsync(national, new
        {
            email,
            displayName = "Compte Fictif",
            providerCompany = "Atelier Fictif",
            accountEndDate = end,
            roleAssignments = new[] { role },
        });
        await ReadAsync(complete, 201);
    }

    [Fact]
    public async Task Refused_creation_creates_no_identity_account()
    {
        var mine = await api.InstitutionAsync();
        var theirs = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(mine);
        var calls = api.Identity.CreateCalls;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        using var national = await PostUserAsync(admin, NewUser(NewEmail(), Grant(Role.NationalAdmin)));
        using var foreign = await PostUserAsync(admin, NewUser(NewEmail(), Grant(Role.Validator, theirs.Ufr)));
        using var partly = await PostUserAsync(admin, NewUser(
            NewEmail(), Grant(Role.Validator, mine.Ufr), Grant(Role.Validator, theirs.Ufr)));
        using var past = await PostUserAsync(admin, NewUser(
            NewEmail(), Grant(Role.Validator, mine.Ufr, today.AddDays(-1))));
        using var twice = await PostUserAsync(admin, NewUser(
            NewEmail(), Grant(Role.Validator, mine.Ufr), Grant(Role.Validator, mine.Ufr)));
        using var empty = await PostUserAsync(admin, NewUser(NewEmail()));

        await ReadAsync(national, 403, "user.role-not-assignable");
        await ReadAsync(foreign, 403, "access.out-of-scope");
        await ReadAsync(partly, 403, "access.out-of-scope");
        await ReadAsync(past, 422, "validation.failed");
        await ReadAsync(twice, 422, "validation.failed");
        await ReadAsync(empty, 422, "validation.failed");
        api.Identity.CreateCalls.ShouldBe(calls);
    }

    [Fact]
    public async Task Account_known_only_by_the_identity_provider_is_neither_adopted_nor_deleted()
    {
        using var national = await api.NationalAsync();
        var email = NewEmail();
        var externalId = api.Identity.Seed(email);

        using var response = await PostUserAsync(national, NewUser(email, Grant(Role.Reader)));

        await ReadAsync(response, 409, "user.duplicate-email");
        api.Identity.Accounts.ShouldContainKey(externalId);
        (await api.ScalarAsync(NoProfile, ("email", email))).ShouldBe(0);
    }

    [Fact]
    public async Task Database_failure_at_commit_leaves_no_identity_account()
    {
        using var national = await api.NationalAsync();
        var email = "panne-" + NewEmail();
        await FailCommitOfAsync("panne-%");
        var calls = api.Identity.CreateCalls;

        using var response = await PostUserAsync(national, NewUser(email, Grant(Role.Reader)));

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        api.Identity.CreateCalls.ShouldBe(calls + 1);
        api.Identity.ByEmail(email).ShouldBeNull();
        (await api.ScalarAsync(NoProfile, ("email", email))).ShouldBe(0);
    }

    [Fact]
    public async Task Failed_compensation_is_reported_without_personal_data()
    {
        using var national = await api.NationalAsync();
        var email = "orphelin-" + NewEmail();
        await FailCommitOfAsync("orphelin-%");
        api.Identity.RefuseDeletion = true;
        var console = Console.Out;
        using var captured = new StringWriter();
        using var synchronized = TextWriter.Synchronized(captured);

        Console.SetOut(synchronized);
        try
        {
            using var response = await PostUserAsync(national, NewUser(email, Grant(Role.Reader)));
            response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        }
        finally
        {
            Console.SetOut(console);
            api.Identity.RefuseDeletion = false;
        }

        // Le compte reste, désactivé et sans rôle : il n'ouvre rien.
        var orphan = api.Identity.ByEmail(email).ShouldNotBeNull();
        orphan.Enabled.ShouldBeFalse();
        orphan.Roles.ShouldBeEmpty();
        var externalId = api.Identity.Accounts.Single(a => ReferenceEquals(a.Value, orphan)).Key;
        var log = captured.ToString();
        log.ShouldContain("Orphan identity account");
        log.ShouldContain(externalId);
        log.ShouldNotContain(email, Case.Insensitive);
    }

    [Fact]
    public async Task Cancelled_request_leaves_no_identity_account()
    {
        using var national = await api.NationalAsync();
        var email = NewEmail();
        using var cancellation = new CancellationTokenSource();
        api.Identity.Created = async () =>
        {
            await cancellation.CancelAsync();
            await Task.Delay(200, Ct);
        };

        try
        {
            await Should.ThrowAsync<OperationCanceledException>(async () =>
            {
                using var response = await national.Client.PostAsJsonAsync(
                    Users, NewUser(email, Grant(Role.Reader)), cancellation.Token);
            });
            await Poll.UntilNotNullAsync(() => Task.FromResult(api.Identity.ByEmail(email) is null ? "deleted" : null));
        }
        finally
        {
            api.Identity.Created = null;
        }

        (await api.ScalarAsync(NoProfile, ("email", email))).ShouldBe(0);
    }

    [Fact]
    public async Task Unavailable_identity_provider_refuses_the_creation()
    {
        using var national = await api.NationalAsync();
        var email = NewEmail();
        api.Identity.Unreachable = true;

        try
        {
            var calls = api.Identity.CreateCalls;
            using var response = await PostUserAsync(national, NewUser(email, Grant(Role.Reader)));

            await ReadAsync(response, 503, "identity.unavailable");
            api.Identity.CreateCalls.ShouldBe(calls + 1);
        }
        finally
        {
            api.Identity.Unreachable = false;
        }

        (await api.ScalarAsync(NoProfile, ("email", email))).ShouldBe(0);
    }

    [Fact]
    public async Task Institution_admin_sees_only_the_accounts_and_rights_of_its_scope()
    {
        var mine = await api.InstitutionAsync();
        var theirs = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(mine);
        using var national = await api.NationalAsync();
        using var inside = await api.ActorAsync(new SubjectAssignment(Role.Validator, mine.Ufr));
        using var outside = await api.ActorAsync(new SubjectAssignment(Role.Validator, theirs.Ufr));
        using var affiliated = await api.ActorAsync(
            new SubjectAssignment(Role.Reader, ScopeUnitId: null),
            new SubjectAssignment(Role.Validator, theirs.Department));
        await api.AffiliateAsync(affiliated.UserId, mine.Id);

        var listed = await ListAsync(admin, "?pageSize=100");

        listed.Order().ShouldBe(new[] { admin.UserId, inside.UserId, affiliated.UserId }.Order());
        using var hidden = await admin.Client.GetAsync($"{Users}/{outside.UserId}", Ct);
        await ReadAsync(hidden, 404, "user.not-found");
        using var unknown = await admin.Client.GetAsync($"{Users}/{Guid.NewGuid()}", Ct);
        await ReadAsync(unknown, 404, "user.not-found");
        var (user, _) = await GetUserAsync(admin.Client, affiliated.UserId);
        RolesOf(user).ShouldBeEmpty();
        user.GetProperty("affiliations").GetArrayLength().ShouldBe(1);
        var (all, _) = await GetUserAsync(national.Client, affiliated.UserId);
        RolesOf(all).ShouldBe([Role.Reader, Role.Validator], ignoreOrder: true);
    }

    [Fact]
    public async Task List_is_filtered_and_paged()
    {
        var institution = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var validator = await api.ActorAsync(new SubjectAssignment(Role.Validator, institution.Department));
        using var supervisor = await api.ActorAsync(new SubjectAssignment(Role.Supervisor, institution.Ufr));

        (await ListAsync(admin, "?role=validator")).ShouldBe([validator.UserId]);
        (await ListAsync(admin, $"?unitId={institution.Department}")).ShouldBe([validator.UserId]);
        (await ListAsync(admin, $"?unitId={institution.Ufr}")).ShouldBe(
            [validator.UserId, supervisor.UserId], ignoreOrder: true);
        (await ListAsync(admin, "?q=" + validator.Subject.ToUpperInvariant())).ShouldBe([validator.UserId]);
        (await ListAsync(admin, "?q=%25")).ShouldBeEmpty();
        (await ListAsync(admin, "?status=suspended")).ShouldBeEmpty();
        (await ListAsync(admin, "?status=active")).Count.ShouldBe(3);
        using var response = await admin.Client.GetAsync($"{Users}?page=2&pageSize=2", Ct);
        var page = await ReadAsync(response, 200);
        page.GetProperty("totalItems").GetInt32().ShouldBe(3);
        page.GetProperty("items").GetArrayLength().ShouldBe(1);
    }

    [Fact]
    public async Task Update_requires_the_current_version()
    {
        var institution = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var target = await api.ActorAsync(new SubjectAssignment(Role.Validator, institution.Ufr));
        var (_, etag) = await GetUserAsync(admin.Client, target.UserId);

        using var missing = await PatchAsync(admin.Client, target.UserId, new { displayName = "Autre Nom" }, ifMatch: null);
        using var updated = await PatchAsync(admin.Client, target.UserId, new { displayName = "Autre Nom" }, etag);
        using var stale = await PatchAsync(admin.Client, target.UserId, new { displayName = "Encore" }, etag);

        await ReadAsync(missing, 428, "concurrency.precondition-required");
        (await ReadAsync(updated, 200)).GetProperty("displayName").GetString().ShouldBe("Autre Nom");
        updated.Headers.ETag!.ToString().ShouldNotBe(etag, StringComparer.Ordinal);
        await ReadAsync(stale, 412, "concurrency.stale");
        await api.ShouldBeAuditedAsync("access.update-user", "success", admin.UserId);
    }

    [Fact]
    public async Task Simultaneous_updates_of_one_version_apply_once()
    {
        using var national = await api.NationalAsync();
        using var target = await api.ActorAsync(new SubjectAssignment(Role.Reader, ScopeUnitId: null));
        var (_, etag) = await GetUserAsync(national.Client, target.UserId);

        var responses = await Task.WhenAll(
            PatchAsync(national.Client, target.UserId, new { displayName = "Premier" }, etag),
            PatchAsync(national.Client, target.UserId, new { displayName = "Second" }, etag));

        responses.Select(r => (int)r.StatusCode).Order().ShouldBe([200, 412]);
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [Fact]
    public async Task Suspension_takes_effect_at_once_and_is_mirrored_to_the_identity_provider()
    {
        var institution = await api.InstitutionAsync();
        using var national = await api.NationalAsync();
        using var target = await api.InstitutionAdminAsync(institution);
        using var before = await target.Client.GetAsync(Users, Ct);
        before.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var suspended = await UpdateAsync(national.Client, target.UserId, new { status = "suspended" });

        (await ReadAsync(suspended, 200)).GetProperty("status").GetString().ShouldBe("suspended");
        using var after = await target.Client.GetAsync(Users, Ct);
        await ReadAsync(after, 403, "access.denied");
        await Poll.UntilNotNullAsync(() => Task.FromResult(
            api.Identity.Accounts.GetValueOrDefault(target.Subject) is { Enabled: false, SessionsEnded: > 0 } found
                ? found
                : null));

        using var reactivated = await UpdateAsync(national.Client, target.UserId, new { status = "active" });
        await ReadAsync(reactivated, 200);
        await Poll.UntilNotNullAsync(() => Task.FromResult(
            api.Identity.Accounts.GetValueOrDefault(target.Subject) is { Enabled: true } found ? found : null));
        using var again = await target.Client.GetAsync(Users, Ct);
        again.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Account_with_a_management_role_outside_the_scope_cannot_be_suspended()
    {
        var mine = await api.InstitutionAsync();
        var theirs = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(mine);
        using var target = await api.ActorAsync(
            new SubjectAssignment(Role.Validator, mine.Ufr),
            new SubjectAssignment(Role.Validator, theirs.Ufr));
        var (_, etag) = await GetUserAsync(admin.Client, target.UserId);

        using var suspended = await PatchAsync(admin.Client, target.UserId, new { status = "suspended" }, etag);
        using var bounded = await PatchAsync(
            admin.Client, target.UserId, new { accountEndDate = new DateOnly(2030, 1, 1) }, etag);

        await ReadAsync(suspended, 403, "access.out-of-scope");
        await ReadAsync(bounded, 403, "access.out-of-scope");
    }

    [Fact]
    public async Task Identity_copy_is_retried_and_replaying_it_changes_nothing()
    {
        using var national = await api.NationalAsync();
        var email = NewEmail();
        api.Identity.FailSetRoles(1);

        using var response = await PostUserAsync(national, NewUser(email, Grant(Role.Reader)));
        var userId = (await ReadAsync(response, 201)).GetProperty("id").GetGuid();

        var account = await Poll.UntilNotNullAsync(() => Task.FromResult(
            api.Identity.ByEmail(email) is { Enabled: true, Emails.IsEmpty: false } found ? found : null));
        account.Emails.ShouldHaveSingleItem().ShouldBe([IdentityAction.VerifyEmail, IdentityAction.UpdatePassword]);
        await using var scope = api.Services.CreateAsyncScope();
        var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
        await bus.InvokeAsync(new SyncIdentityAccount(userId), Ct);
        await bus.InvokeAsync(new SyncIdentityAccount(userId), Ct);
        account.Enabled.ShouldBeTrue();
        account.Roles.ShouldBe([Role.Reader]);
        account.Emails.Count.ShouldBe(1);
    }

    private static Task<HttpResponseMessage> PostUserAsync(Actor actor, object body) =>
        actor.Client.PostAsJsonAsync(Users, body, Ct);

    private static string[] RolesOf(JsonElement user) =>
        [.. user.GetProperty("roleAssignments").EnumerateArray().Select(a => a.GetProperty("role").GetString()!)];

    private static async Task<IReadOnlyList<Guid>> ListAsync(Actor actor, string query)
    {
        using var response = await actor.Client.GetAsync(Users + query, Ct);
        var page = await ReadAsync(response, 200);
        return [.. page.GetProperty("items").EnumerateArray().Select(u => u.GetProperty("id").GetGuid())];
    }

    // Déclencheur différé : l'écriture réussit, la validation de la transaction échoue.
    private Task FailCommitOfAsync(string pattern)
    {
        var name = "test_fail_" + Guid.NewGuid().ToString("N")[..12];
        return api.SqlAsync($"""
            CREATE FUNCTION public.{name}() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN RAISE EXCEPTION 'panne provoquee'; END $$;
            CREATE CONSTRAINT TRIGGER {name} AFTER INSERT ON access.user_profile
            DEFERRABLE INITIALLY DEFERRED FOR EACH ROW WHEN (NEW.email LIKE '{pattern}')
            EXECUTE FUNCTION public.{name}();
            """);
    }
}
