using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using Pnmt.Organization.Contracts;
using Shouldly;

using static Pnmt.IntegrationTests.Access.AccessApiFixture;

namespace Pnmt.IntegrationTests.Access;

/// <summary>Attribution, révocation et confirmation des rôles (US-006, US-007, US-015).</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class RolesTests(AccessApiFixture api) : IClassFixture<AccessApiFixture>
{
    private const string Confirmed =
        "SELECT count(*) FROM access.role_assignment WHERE id = ANY(@ids) AND confirmed_at IS NOT NULL";

    [Fact]
    public async Task US006_Validator_scope_covers_the_ufr_and_its_descendants()
    {
        var institution = await api.InstitutionAsync();
        var other = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var target = await api.ActorAsync(new SubjectAssignment(Role.Depositor, institution.Id));
        (await ValidatorCoversAsync(target, institution.Ufr)).ShouldBeFalse();

        using var assigned = await AssignAsync(admin, target.UserId, Grant(Role.Validator, institution.Ufr));

        var assignment = await ReadAsync(assigned, 201);
        assignment.GetProperty("scopeUnitId").GetGuid().ShouldBe(institution.Ufr);
        assignment.GetProperty("scopeUnitName").GetString().ShouldBe("UFR");
        (await ValidatorCoversAsync(target, institution.Ufr)).ShouldBeTrue();
        (await ValidatorCoversAsync(target, institution.Department)).ShouldBeTrue();
        (await ValidatorCoversAsync(target, institution.Id)).ShouldBeFalse();
        (await ValidatorCoversAsync(target, other.Ufr)).ShouldBeFalse();
    }

    [Fact]
    public async Task US006_Unassignable_role_or_foreign_scope_is_refused()
    {
        var mine = await api.InstitutionAsync();
        var theirs = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(mine);
        using var target = await api.ActorAsync(new SubjectAssignment(Role.Depositor, mine.Id));

        using var peer = await AssignAsync(admin, target.UserId, Grant(Role.InstitutionAdmin, mine.Id));
        using var national = await AssignAsync(admin, target.UserId, Grant(Role.NationalAdmin));
        using var provider = await AssignAsync(admin, target.UserId, Grant(Role.DigitizationProvider, mine.Id));
        using var foreign = await AssignAsync(admin, target.UserId, Grant(Role.Validator, theirs.Id));
        using var unknownUnit = await AssignAsync(admin, target.UserId, Grant(Role.Validator, Guid.NewGuid()));

        await ReadAsync(peer, 403, "user.role-not-assignable");
        await ReadAsync(national, 403, "user.role-not-assignable");
        await ReadAsync(provider, 403, "user.role-not-assignable");
        await ReadAsync(foreign, 403, "access.out-of-scope");
        await ReadAsync(unknownUnit, 403, "access.out-of-scope");
        (await api.ScalarAsync(
            "SELECT count(*) FROM access.role_assignment WHERE user_id = @user", ("user", target.UserId))).ShouldBe(1);
        await api.ShouldBeAuditedAsync("access.assign-role", "denied", admin.UserId, count: 5);
    }

    [Fact]
    public async Task US006_Own_roles_cannot_be_changed()
    {
        var institution = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        var (self, etag) = await GetUserAsync(admin.Client, admin.UserId);
        var own = self.GetProperty("roleAssignments")[0].GetProperty("id").GetGuid();

        using var assign = await AssignAsync(admin, admin.UserId, Grant(Role.Validator, institution.Id));
        using var revoke = await admin.Client.DeleteAsync($"{Assignments(admin.UserId)}/{own}", Ct);
        using var suspend = await PatchAsync(admin.Client, admin.UserId, new { status = "suspended" }, etag);
        using var confirm = await ConfirmAsync(admin, own);

        await ReadAsync(assign, 403, "user.self-change-forbidden");
        await ReadAsync(revoke, 403, "user.self-change-forbidden");
        await ReadAsync(suspend, 403, "user.self-change-forbidden");
        await ReadAsync(confirm, 403, "user.self-change-forbidden");
        await api.ShouldBeAuditedAsync("access.assign-role", "denied", admin.UserId);
        await api.ShouldBeAuditedAsync("access.revoke-role", "denied", admin.UserId);
        await api.ShouldBeAuditedAsync("access.update-user", "denied", admin.UserId);
    }

    [Fact]
    public async Task US007_Last_two_national_admins_are_protected()
    {
        // La règle compte tous les comptes de la base : ceux des autres tests sont retirés.
        await api.SqlAsync("UPDATE access.role_assignment SET revoked_at = now() WHERE role = 'national-admin'");
        using var first = await api.NationalAsync();
        using var second = await api.NationalAsync();
        var secondAssignment = await AssignmentOfAsync(second.UserId);

        using var revoked = await first.Client.DeleteAsync($"{Assignments(second.UserId)}/{secondAssignment}", Ct);
        using var suspended = await UpdateAsync(first.Client, second.UserId, new { status = "suspended" });
        using var disabled = await UpdateAsync(first.Client, second.UserId, new { status = "disabled" });
        using var bounded = await UpdateAsync(first.Client, second.UserId, new { accountEndDate = new DateOnly(2030, 1, 1) });

        await ReadAsync(revoked, 409, "user.last-national-admins");
        await ReadAsync(suspended, 409, "user.last-national-admins");
        await ReadAsync(disabled, 409, "user.last-national-admins");
        await ReadAsync(bounded, 409, "user.last-national-admins");

        // À trois, deux retraits simultanés : un seul passe.
        for (var round = 0; round < 3; round++)
        {
            await api.SqlAsync(
                $"UPDATE access.role_assignment SET revoked_at = now() WHERE role = 'national-admin' AND user_id <> '{first.UserId}'");
            using var left = await api.NationalAsync();
            using var right = await api.NationalAsync();
            var leftAssignment = await AssignmentOfAsync(left.UserId);
            var rightAssignment = await AssignmentOfAsync(right.UserId);

            var responses = await Task.WhenAll(
                first.Client.DeleteAsync($"{Assignments(left.UserId)}/{leftAssignment}", Ct),
                first.Client.DeleteAsync($"{Assignments(right.UserId)}/{rightAssignment}", Ct));

            responses.Select(r => (int)r.StatusCode).Order().ShouldBe([204, 409]);
            (await api.ScalarAsync(
                "SELECT count(*) FROM access.role_assignment WHERE role = 'national-admin' AND revoked_at IS NULL"))
                .ShouldBe(2);
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task US007_A_never_connected_national_admin_does_not_count()
    {
        await api.SqlAsync("UPDATE access.role_assignment SET revoked_at = now() WHERE role = 'national-admin'");
        using var actor = await api.NationalAsync();
        using var connected = await api.NationalAsync();
        // N'appelle jamais : un premier appel avec second facteur le ferait compter.
        using var never = await api.NationalAsync(connected: false);
        var connectedAssignment = await AssignmentOfAsync(connected.UserId);

        // Trois comptes mais deux connectés : en retirer un n'en laisserait qu'un qui compte.
        using var revoked = await actor.Client.DeleteAsync($"{Assignments(connected.UserId)}/{connectedAssignment}", Ct);
        using var suspended = await UpdateAsync(actor.Client, connected.UserId, new { status = "suspended" });
        using var disabled = await UpdateAsync(actor.Client, connected.UserId, new { status = "disabled" });
        using var bounded = await UpdateAsync(actor.Client, connected.UserId, new { accountEndDate = new DateOnly(2030, 1, 1) });

        await ReadAsync(revoked, 409, "user.last-national-admins");
        await ReadAsync(suspended, 409, "user.last-national-admins");
        await ReadAsync(disabled, 409, "user.last-national-admins");
        await ReadAsync(bounded, 409, "user.last-national-admins");

        // Retirer le compte jamais connecté ne réduit pas le nombre.
        using var suspendedNever = await UpdateAsync(actor.Client, never.UserId, new { status = "suspended" });
        using var revokedNever = await actor.Client.DeleteAsync(
            $"{Assignments(never.UserId)}/{await AssignmentOfAsync(never.UserId)}", Ct);
        await ReadAsync(suspendedNever, 200);
        revokedNever.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Seul connecté, comme après --bootstrap-admin : il peut toujours en créer un second.
        await api.SqlAsync(
            $"UPDATE access.role_assignment SET revoked_at = now() WHERE role = 'national-admin' AND user_id <> '{actor.UserId}'");
        using var next = await api.ReaderAsync();
        using var granted = await AssignAsync(actor, next.UserId, Grant(Role.NationalAdmin));
        await ReadAsync(granted, 201);
    }

    [Fact]
    public async Task US007_A_national_admin_counts_after_a_second_factor_sign_in()
    {
        await api.SqlAsync("UPDATE access.role_assignment SET revoked_at = now() WHERE role = 'national-admin'");
        using var actor = await api.NationalAsync();
        using var target = await api.NationalAsync();
        using var other = await api.ActorAsync(
            new SubjectAssignment(Role.NationalAdmin, ScopeUnitId: null),
            new SubjectAssignment(Role.Reader, ScopeUnitId: null));
        var assignment = $"{Assignments(target.UserId)}/{await AssignmentOfAsync(target.UserId)}";
        var authenticatedAt = DateTimeOffset.UtcNow.AddMinutes(-1);
        var email = NewEmail();
        const string Factor = "SELECT count(*) FROM access.user_profile WHERE id = @user AND mfa_login_at IS NOT NULL";

        // Mot de passe seul : connecté, mais pas compté. Le sujet est alors en cache.
        using var password = api.SignIn(other.Subject, email, authenticatedAt);
        using var first = await password.GetAsync(Me, Ct);
        await ReadAsync(first, 200);
        (await api.ScalarAsync(Factor, ("user", other.UserId))).ShouldBe(0);
        using var refused = await actor.Client.DeleteAsync(assignment, Ct);
        await ReadAsync(refused, 409, "user.last-national-admins");

        // Élévation : même auth_time, second facteur.
        using var elevated = api.CreateClient(api.Tokens.Create(
            other.Subject, acr: "mfa", email: email, authenticatedAt: authenticatedAt));
        using var second = await elevated.GetAsync(Me, Ct);
        await ReadAsync(second, 200);
        (await api.ScalarAsync(Factor, ("user", other.UserId))).ShouldBe(1);

        using var revoked = await actor.Client.DeleteAsync(assignment, Ct);
        revoked.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task US007_Postponing_a_national_admin_end_date_is_allowed()
    {
        await api.SqlAsync("UPDATE access.role_assignment SET revoked_at = now() WHERE role = 'national-admin'");
        using var actor = await api.NationalAsync();
        using var target = await api.NationalAsync();
        var soon = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(1);

        using var firstDate = await UpdateAsync(actor.Client, target.UserId, new { accountEndDate = soon });
        await ReadAsync(firstDate, 409, "user.last-national-admins");

        await api.SqlAsync(
            $"UPDATE access.user_profile SET account_end_date = current_date + 365 WHERE id = '{target.UserId}'");
        using var advanced = await UpdateAsync(actor.Client, target.UserId, new { accountEndDate = soon.AddDays(-30) });
        using var postponed = await UpdateAsync(actor.Client, target.UserId, new { accountEndDate = soon.AddYears(1) });

        await ReadAsync(advanced, 409, "user.last-national-admins");
        await ReadAsync(postponed, 200);
    }

    [Fact]
    public async Task US007_An_institution_admin_account_is_managed_by_national_admins_only()
    {
        var institution = await api.InstitutionAsync();
        using var national = await api.NationalAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var peer = await api.InstitutionAdminAsync(institution);
        using var librarian = await api.ActorAsync(new SubjectAssignment(Role.LibraryManager, institution.Id));
        var endDate = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(1);

        using var suspended = await UpdateAsync(admin.Client, peer.UserId, new { status = "suspended" });
        using var disabled = await UpdateAsync(admin.Client, peer.UserId, new { status = "disabled" });
        using var bounded = await UpdateAsync(admin.Client, peer.UserId, new { accountEndDate = endDate });
        await ReadAsync(suspended, 403, "user.role-not-assignable");
        await ReadAsync(disabled, 403, "user.role-not-assignable");
        await ReadAsync(bounded, 403, "user.role-not-assignable");

        // Le nom d'un autre institution-admin, ou d'un national-admin rattaché à l'établissement, non plus.
        await api.AffiliateAsync(national.UserId, institution.Id);
        using var renamed = await UpdateAsync(admin.Client, peer.UserId, new { displayName = "Compte Fictif Renommé" });
        using var renamedNational = await UpdateAsync(admin.Client, national.UserId, new { displayName = "Autre Nom" });
        using var renamedLibrarian = await UpdateAsync(admin.Client, librarian.UserId, new { displayName = "Autre Nom" });
        using var renamedByNational = await UpdateAsync(national.Client, peer.UserId, new { displayName = "Nouveau Nom" });
        await ReadAsync(renamed, 403, "user.role-not-assignable");
        await ReadAsync(renamedNational, 403, "user.role-not-assignable");
        await ReadAsync(renamedLibrarian, 200);
        await ReadAsync(renamedByNational, 200);
        using var byNational = await UpdateAsync(national.Client, peer.UserId, new { status = "suspended" });
        await ReadAsync(byNational, 200);

        using var reactivated = await UpdateAsync(admin.Client, peer.UserId, new { status = "active" });
        await ReadAsync(reactivated, 403, "user.role-not-assignable");

        using var other = await UpdateAsync(admin.Client, librarian.UserId, new { status = "suspended" });
        await ReadAsync(other, 200);
        await api.ShouldBeAuditedAsync("access.update-user", "denied", admin.UserId, count: 6);
    }

    [Fact]
    public async Task Revocation_is_effective_at_once_announced_and_mirrored()
    {
        var institution = await api.InstitutionAsync();
        using var national = await api.NationalAsync();
        using var target = await api.InstitutionAdminAsync(institution);
        (await StatusAsync(target, Users)).ShouldBe(HttpStatusCode.OK);
        var (user, _) = await GetUserAsync(national.Client, target.UserId);
        var assignmentId = user.GetProperty("roleAssignments")[0].GetProperty("id").GetGuid();

        using var revoked = await national.Client.DeleteAsync($"{Assignments(target.UserId)}/{assignmentId}", Ct);
        using var again = await national.Client.DeleteAsync($"{Assignments(target.UserId)}/{assignmentId}", Ct);

        revoked.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await ReadAsync(again, 404, "user.role-assignment-not-found");
        (await StatusAsync(target, Users)).ShouldBe(HttpStatusCode.Forbidden);
        var announced = api.Events.Of<RoleRevokedV1>().Where(e => e.AssignmentId == assignmentId).ShouldHaveSingleItem();
        announced.Reason.ShouldBe("manual");
        announced.UserId.ShouldBe(target.UserId);
        await Poll.UntilNotNullAsync(() => Task.FromResult(
            api.Identity.Accounts.GetValueOrDefault(target.Subject) is { Roles.Count: 0 } found ? found : null));
        await api.ShouldBeAuditedAsync("access.revoke-role", "success", national.UserId);
    }

    [Fact]
    public async Task Assignment_shape_and_duplicates_are_refused()
    {
        var institution = await api.InstitutionAsync();
        using var national = await api.NationalAsync();
        using var target = await api.ActorAsync(new SubjectAssignment(Role.Reader, ScopeUnitId: null));

        using var scoped = await AssignAsync(national, target.UserId, Grant(Role.NationalAdmin, institution.Id));
        using var unscoped = await AssignAsync(national, target.UserId, Grant(Role.Validator));
        using var unknown = await AssignAsync(national, target.UserId, Grant("intrus"));
        using var notRoot = await AssignAsync(national, target.UserId, Grant(Role.InstitutionAdmin, institution.Ufr));
        using var missingCompany = await AssignAsync(
            national, target.UserId, Grant(Role.DigitizationProvider, institution.Id));
        using var granted = await AssignAsync(national, target.UserId, Grant(Role.Validator, institution.Ufr));
        using var twice = await AssignAsync(national, target.UserId, Grant(Role.Validator, institution.Ufr));
        using var nobody = await AssignAsync(national, Guid.NewGuid(), Grant(Role.Validator, institution.Ufr));

        await ReadAsync(scoped, 422, "validation.failed");
        await ReadAsync(unscoped, 422, "validation.failed");
        await ReadAsync(unknown, 422, "validation.failed");
        await ReadAsync(notRoot, 422, "validation.failed");
        await ReadAsync(missingCompany, 422, "validation.failed");
        await ReadAsync(granted, 201);
        await ReadAsync(twice, 409, "user.role-already-assigned");
        await ReadAsync(nobody, 404, "user.not-found");
        api.Events.Of<RoleAssignedV1>().Where(e => e.UserId == target.UserId).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task US015_Assignments_are_confirmed()
    {
        var institution = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var first = await api.ActorAsync(new SubjectAssignment(Role.Validator, institution.Ufr));
        using var second = await api.ActorAsync(new SubjectAssignment(Role.Supervisor, institution.Department));
        Guid[] ids = [await AssignmentOfAsync(first.UserId), await AssignmentOfAsync(second.UserId)];

        using var response = await ConfirmAsync(admin, ids);

        (await ReadAsync(response, 200)).GetProperty("confirmed").GetInt32().ShouldBe(2);
        (await api.ScalarAsync(Confirmed, ("ids", ids))).ShouldBe(2);
        await api.ShouldBeAuditedAsync("access.confirm-role-assignments", "success", admin.UserId);
    }

    [Fact]
    public async Task US015_Confirmation_is_all_or_nothing()
    {
        var mine = await api.InstitutionAsync();
        var theirs = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(mine);
        using var inside = await api.ActorAsync(new SubjectAssignment(Role.Validator, mine.Ufr));
        using var outside = await api.ActorAsync(new SubjectAssignment(Role.Validator, theirs.Ufr));
        var allowed = await AssignmentOfAsync(inside.UserId);
        var foreign = await AssignmentOfAsync(outside.UserId);
        var own = await AssignmentOfAsync(admin.UserId);

        using var mixed = await ConfirmAsync(admin, allowed, foreign);
        using var self = await ConfirmAsync(admin, allowed, own);
        using var unknown = await ConfirmAsync(admin, allowed, Guid.NewGuid());
        using var empty = await ConfirmAsync(admin);

        await ReadAsync(mixed, 403, "access.out-of-scope");
        await ReadAsync(self, 403, "user.self-change-forbidden");
        await ReadAsync(unknown, 403, "access.out-of-scope");
        await ReadAsync(empty, 422, "validation.failed");
        (await api.ScalarAsync(Confirmed, ("ids", new[] { allowed, foreign, own }))).ShouldBe(0);
    }

    // Aucune politique de l'itération n'ouvre une opération au validateur : sa portée est lue telle que la requête la
    // verrait (résolution de l'utilisateur, puis hiérarchie des unités, comme IScopeGuard).
    private async Task<bool> ValidatorCoversAsync(Actor actor, Guid unitId)
    {
        await using var scope = api.Services.CreateAsyncScope();
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", actor.Subject)], "test"));
        var subject = await scope.ServiceProvider.GetRequiredService<ISubjectResolver>().ResolveAsync(principal, Ct);
        var organization = scope.ServiceProvider.GetRequiredService<IOrganizationModule>();
        foreach (var assignment in subject!.Assignments.Where(a => string.Equals(a.Role, Role.Validator, StringComparison.Ordinal)))
        {
            if (await organization.IsAncestorOrSelfAsync(assignment.ScopeUnitId!.Value, unitId, Ct))
            {
                return true;
            }
        }

        return false;
    }

    private static Task<HttpResponseMessage> AssignAsync(Actor actor, Guid userId, object body) =>
        actor.Client.PostAsJsonAsync(Assignments(userId), body, Ct);

    private static Task<HttpResponseMessage> ConfirmAsync(Actor actor, params Guid[] assignmentIds) =>
        actor.Client.PostAsJsonAsync(Confirmations, new { assignmentIds }, Ct);

    private static async Task<HttpStatusCode> StatusAsync(Actor actor, string path)
    {
        using var response = await actor.Client.GetAsync(path, Ct);
        return response.StatusCode;
    }

    /// <summary>Affectation d'un compte qui n'en a qu'une.</summary>
    private async Task<Guid> AssignmentOfAsync(Guid userId)
    {
        await using var connection = new Npgsql.NpgsqlConnection(api.Settings["ConnectionStrings:Pnmt"]);
        await connection.OpenAsync(Ct);
        await using var command = new Npgsql.NpgsqlCommand(
            "SELECT id FROM access.role_assignment WHERE user_id = @user", connection);
        command.Parameters.AddWithValue("user", userId);
        return (Guid)(await command.ExecuteScalarAsync(Ct))!;
    }
}
