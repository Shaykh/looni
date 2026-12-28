using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Pnmt.Access.Application.Identity;
using Pnmt.Infrastructure.Common.Identity;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;
using Wolverine;

using static Pnmt.IntegrationTests.Access.AccessApiFixture;

namespace Pnmt.IntegrationTests.Access;

/// <summary>
/// Limites d'un administrateur d'établissement sur les comptes de sa portée (RG-018, RG-023), dates de fin de compte,
/// courriel d'activation et saisies refusées.
/// </summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class AccountManagementTests(AccessApiFixture api) : IClassFixture<AccessApiFixture>
{
    private const string Company = "Atelier Fictif";

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task US014_An_institution_admin_may_only_suspend_a_provider()
    {
        var institution = await api.InstitutionAsync();
        using var national = await api.NationalAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        var provider = await ProviderAsync(national, institution);
        object[] reserved =
        [
            new { status = "disabled" },
            new { providerCompany = "Autre atelier" },
            new { accountEndDate = Today.AddYears(20) },
            new { accountEndDate = (DateOnly?)null },
        ];

        foreach (var body in reserved)
        {
            using var refused = await UpdateAsync(admin.Client, provider, body);
            await ReadAsync(refused, 403, "user.role-not-assignable");
        }

        using var suspended = await UpdateAsync(admin.Client, provider, new { status = "suspended" });
        await ReadAsync(suspended, 200);
        using var lifted = await UpdateAsync(admin.Client, provider, new { status = "active" });
        await ReadAsync(lifted, 403, "user.role-not-assignable");
        var (unchanged, _) = await GetUserAsync(national.Client, provider);
        unchanged.GetProperty("status").GetString().ShouldBe("suspended");
        unchanged.GetProperty("providerCompany").GetString().ShouldBe(Company);
        unchanged.GetProperty("accountEndDate").GetString().ShouldBe(Iso(Today.AddDays(30)));

        using var disabled = await UpdateAsync(national.Client, provider, new { status = "disabled" });
        await ReadAsync(disabled, 200);
        using var resuspended = await UpdateAsync(admin.Client, provider, new { status = "suspended" });
        await ReadAsync(resuspended, 403, "user.role-not-assignable");

        // Affectation échue mais non révoquée : le compte reste celui d'un prestataire.
        await api.AffiliateAsync(provider, institution.Id);
        await api.SqlAsync(
            $"UPDATE access.role_assignment SET end_date = current_date - 1 WHERE user_id = '{provider}' AND role = 'digitization-provider'");
        using var extended = await UpdateAsync(admin.Client, provider, new { accountEndDate = Today.AddYears(20) });
        using var renamedCompany = await UpdateAsync(admin.Client, provider, new { providerCompany = "Autre atelier" });
        using var reactivated = await UpdateAsync(admin.Client, provider, new { status = "active" });
        await ReadAsync(extended, 403, "user.role-not-assignable");
        await ReadAsync(renamedCompany, 403, "user.role-not-assignable");
        await ReadAsync(reactivated, 403, "user.role-not-assignable");

        using var byNational = await UpdateAsync(
            national.Client,
            provider,
            new { status = "active", providerCompany = "Autre atelier", accountEndDate = Today.AddDays(90) });
        await ReadAsync(byNational, 200);
        await api.ShouldBeAuditedAsync("access.update-user", "denied", admin.UserId, count: 9);
    }

    [Fact]
    public async Task RG018_Only_a_national_admin_removes_an_account_end_date()
    {
        var institution = await api.InstitutionAsync();
        using var national = await api.NationalAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var librarian = await api.ActorAsync(new SubjectAssignment(Role.LibraryManager, institution.Id));
        using var bounded = await UpdateAsync(national.Client, librarian.UserId, new { accountEndDate = Today.AddDays(30) });
        await ReadAsync(bounded, 200);

        using var refused = await UpdateAsync(admin.Client, librarian.UserId, new { accountEndDate = (DateOnly?)null });
        using var absent = await UpdateAsync(admin.Client, librarian.UserId, new { displayName = "Compte Renommé" });
        await ReadAsync(refused, 403, "access.denied");
        (await ReadAsync(absent, 200)).GetProperty("accountEndDate").GetString().ShouldBe(Iso(Today.AddDays(30)));

        // Compte échu : retirer la date le réactive, chez le fournisseur d'identité aussi.
        await api.SqlAsync(
            $"UPDATE access.user_profile SET account_end_date = current_date - 1 WHERE id = '{librarian.UserId}'");
        using var removed = await UpdateAsync(national.Client, librarian.UserId, new { accountEndDate = (DateOnly?)null });
        var user = await ReadAsync(removed, 200);
        (!user.TryGetProperty("accountEndDate", out var date) || date.ValueKind == JsonValueKind.Null).ShouldBeTrue();
        await Poll.UntilNotNullAsync(() => Task.FromResult(
            api.Identity.Accounts.TryGetValue(librarian.Subject, out var account) && account.Enabled ? "enabled" : null));

        var provider = await ProviderAsync(national, institution);
        using var withoutDate = await UpdateAsync(national.Client, provider, new { accountEndDate = (DateOnly?)null });
        (await ReadAsync(withoutDate, 422, "validation.failed")).GetProperty("errors")
            .TryGetProperty("accountEndDate", out _).ShouldBeTrue();
        (await GetUserAsync(national.Client, provider)).User.GetProperty("accountEndDate").GetString()
            .ShouldBe(Iso(Today.AddDays(30)));
    }

    [Fact]
    public async Task RG018_An_institution_admin_does_not_lift_a_national_decision()
    {
        var institution = await api.InstitutionAsync();
        using var national = await api.NationalAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var librarian = await api.ActorAsync(new SubjectAssignment(Role.LibraryManager, institution.Id));
        var target = librarian.UserId;

        // Son propre arrêt : il le lève.
        await ShouldUpdateAsync(admin, target, "suspended", 200);
        await ShouldUpdateAsync(admin, target, "active", 200);

        foreach (var decided in new[] { "suspended", "disabled" })
        {
            await ShouldUpdateAsync(national, target, decided, 200);
            await ShouldUpdateAsync(admin, target, "active", 403);
            await ShouldUpdateAsync(national, target, "active", 200);
        }

        await ShouldUpdateAsync(national, target, "disabled", 200);
        await ShouldUpdateAsync(admin, target, "suspended", 403);

        // Un national-admin qui confirme un arrêt le reprend à son compte.
        await ShouldUpdateAsync(national, target, "active", 200);
        await ShouldUpdateAsync(admin, target, "suspended", 200);
        await ShouldUpdateAsync(national, target, "suspended", 200);
        await ShouldUpdateAsync(admin, target, "active", 403);

        // Origine inconnue (ligne antérieure ou changement automatique) : comme une décision nationale.
        await api.SqlAsync(
            $"UPDATE access.user_profile SET status = 'suspended', status_liftable_by_institution = DEFAULT WHERE id = '{target}'");
        await ShouldUpdateAsync(admin, target, "active", 403);
        await ShouldUpdateAsync(national, target, "active", 200);
    }

    [Fact]
    public async Task US006_Activation_email_waits_for_the_account_to_be_active()
    {
        using var national = await api.NationalAsync();
        var email = NewEmail();
        api.Identity.FailSetRoles(int.MaxValue);
        Guid userId;
        try
        {
            using var created = await national.Client.PostAsJsonAsync(Users, NewUser(email, Grant(Role.Reader)), Ct);
            userId = (await ReadAsync(created, 201)).GetProperty("id").GetGuid();
            using var suspended = await UpdateAsync(national.Client, userId, new { status = "suspended" });
            await ReadAsync(suspended, 200);
        }
        finally
        {
            api.Identity.FailSetRoles(0);
        }

        // Les deux recopies, rejouées, voient un compte suspendu : aucun courriel.
        var account = await Poll.UntilNotNullAsync(() => Task.FromResult(
            api.Identity.ByEmail(email) is { SessionsEnded: >= 2 } found ? found : null));
        account.Emails.ShouldBeEmpty();

        using var reactivated = await UpdateAsync(national.Client, userId, new { status = "active" });
        await ReadAsync(reactivated, 200);
        await Poll.UntilNotNullAsync(() => Task.FromResult(account.Emails.IsEmpty ? null : "sent"));

        await using var scope = api.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(new SyncIdentityAccount(userId), Ct);
        account.Emails.ShouldHaveSingleItem().ShouldBe([IdentityAction.VerifyEmail, IdentityAction.UpdatePassword]);
    }

    [Fact]
    public async Task US007_A_past_account_end_date_is_refused_on_update()
    {
        using var national = await api.NationalAsync();
        using var target = await api.ReaderAsync();

        foreach (var date in new[] { Today.AddDays(-1), Today })
        {
            using var refused = await UpdateAsync(national.Client, target.UserId, new { accountEndDate = date });
            (await ReadAsync(refused, 422, "validation.failed")).GetProperty("errors")
                .TryGetProperty("accountEndDate", out _).ShouldBeTrue();
        }

        using var accepted = await UpdateAsync(national.Client, target.UserId, new { accountEndDate = Today.AddDays(1) });
        await ReadAsync(accepted, 200);

        // La règle ne vise qu'un changement : une date déjà passée, renvoyée telle quelle, n'empêche rien.
        await api.SqlAsync(
            $"UPDATE access.user_profile SET account_end_date = current_date - 1 WHERE id = '{target.UserId}'");
        using var same = await UpdateAsync(
            national.Client, target.UserId, new { accountEndDate = Today.AddDays(-1), displayName = "Compte Renommé" });
        await ReadAsync(same, 200);
    }

    [Fact]
    public async Task US006_The_reader_role_takes_no_scope()
    {
        var institution = await api.InstitutionAsync();
        using var national = await api.NationalAsync();
        using var target = await api.ReaderAsync();
        var email = NewEmail();

        using var assigned = await national.Client.PostAsJsonAsync(
            Assignments(target.UserId), Grant(Role.Reader, institution.Id), Ct);
        using var created = await national.Client.PostAsJsonAsync(
            Users, NewUser(email, Grant(Role.Reader, institution.Id)), Ct);

        (await ReadAsync(assigned, 422, "validation.failed")).GetProperty("errors")
            .TryGetProperty("scopeUnitId", out _).ShouldBeTrue();
        (await ReadAsync(created, 422, "validation.failed")).GetProperty("errors")
            .TryGetProperty("roleAssignments[0].scopeUnitId", out _).ShouldBeTrue();

        // Création et première connexion donnent le lecteur sans portée.
        using var account = await national.Client.PostAsJsonAsync(
            Users, NewUser(email, Grant(Role.LibraryManager, institution.Id)), Ct);
        var userId = (await ReadAsync(account, 201)).GetProperty("id").GetGuid();
        using var first = api.SignIn(Guid.NewGuid().ToString(), NewEmail());
        using var me = await first.GetAsync(Me, Ct);
        var signedIn = (await ReadAsync(me, 200)).GetProperty("id").GetGuid();
        (await api.ScalarAsync(
            "SELECT count(*) FROM access.role_assignment WHERE user_id IN (@created, @signed) AND role = 'reader' AND scope_unit_id IS NULL",
            ("created", userId), ("signed", signedIn))).ShouldBe(2);
    }

    [Fact]
    public async Task RG018_A_stop_reserved_to_national_administrators_is_exposed_and_audited()
    {
        var institution = await api.InstitutionAsync();
        using var national = await api.NationalAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var librarian = await api.ActorAsync(new SubjectAssignment(Role.LibraryManager, institution.Id));
        var provider = await ProviderAsync(national, institution);

        (await ReservedAsync(admin, librarian.UserId)).ShouldBeFalse();
        await ShouldUpdateAsync(admin, librarian.UserId, "suspended", 200);
        (await ReservedAsync(admin, librarian.UserId)).ShouldBeFalse();
        // Reprise par un national-admin : même statut, droit différent.
        using var takenOver = await UpdateAsync(national.Client, librarian.UserId, new { status = "suspended" });
        (await ReadAsync(takenOver, 200)).GetProperty("statusReservedToNational").GetBoolean().ShouldBeTrue();
        await Poll.UntilNotNullAsync(async () => await api.ScalarAsync(
            "SELECT count(*) FROM audit.audit_entry WHERE resource_id = @user " +
            "AND before->>'status' = after->>'status' " +
            "AND before->>'statusLiftableByInstitution' = 'true' AND after->>'statusLiftableByInstitution' = 'false'",
            ("user", librarian.UserId)) == 1 ? "audited" : null);
        // Le prestataire : la suspension est ouverte à l'établissement, pas la réactivation.
        using var suspended = await UpdateAsync(admin.Client, provider, new { status = "suspended" });
        (await ReadAsync(suspended, 200)).GetProperty("statusReservedToNational").GetBoolean().ShouldBeTrue();

        using var list = await admin.Client.GetAsync(Users + "?pageSize=100", Ct);
        var reserved = (await ReadAsync(list, 200)).GetProperty("items").EnumerateArray().ToDictionary(
            item => item.GetProperty("id").GetGuid(), item => item.GetProperty("statusReservedToNational").GetBoolean());
        reserved[librarian.UserId].ShouldBeTrue();
        reserved[provider].ShouldBeTrue();
        reserved[admin.UserId].ShouldBeFalse();
    }

    [Fact]
    public async Task RG018_A_national_end_date_is_a_ceiling_for_institution_admins()
    {
        var institution = await api.InstitutionAsync();
        using var national = await api.NationalAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var librarian = await api.ActorAsync(new SubjectAssignment(Role.LibraryManager, institution.Id));
        var target = librarian.UserId;

        await ShouldDateAsync(national, target, Today.AddDays(30), 200);
        await ShouldDateAsync(admin, target, Today.AddDays(10), 200);
        await ShouldDateAsync(admin, target, Today.AddDays(30), 200);
        using var beyond = await UpdateAsync(
            admin.Client, target, new { accountEndDate = Today.AddDays(31), displayName = "Nom Refusé" });
        await ReadAsync(beyond, 403, "access.denied");
        var unchanged = (await GetUserAsync(admin.Client, target)).User;
        unchanged.GetProperty("accountEndDate").GetString().ShouldBe(Iso(Today.AddDays(30)));
        unchanged.GetProperty("displayName").GetString().ShouldNotBe("Nom Refusé", StringComparer.Ordinal);
        // Date échue sous un plafond : elle revient jusqu'à lui, pas au-delà.
        await api.SqlAsync($"UPDATE access.user_profile SET account_end_date = current_date - 1 WHERE id = '{target}'");
        await ShouldDateAsync(admin, target, Today.AddDays(31), 403);
        await ShouldDateAsync(admin, target, Today.AddDays(30), 200);

        // Retirée par un national-admin : plus de plafond, et celle que l'établissement pose n'en crée pas.
        using var removed = await UpdateAsync(national.Client, target, new { accountEndDate = (DateOnly?)null });
        await ReadAsync(removed, 200);
        await ShouldDateAsync(admin, target, Today.AddDays(5), 200);
        await ShouldDateAsync(admin, target, Today.AddDays(400), 200);
        await api.SqlAsync($"UPDATE access.user_profile SET account_end_date = current_date - 1 WHERE id = '{target}'");
        await ShouldDateAsync(admin, target, Today.AddDays(50), 200);

        // La même date renvoyée par un national-admin devient la sienne.
        await ShouldDateAsync(national, target, Today.AddDays(50), 200);
        await ShouldDateAsync(admin, target, Today.AddDays(51), 403);
        await Poll.UntilNotNullAsync(async () => await api.ScalarAsync(
            "SELECT count(*) FROM audit.audit_entry WHERE resource_id = @user AND before->>'nationalEndDateCeiling' IS NULL " +
            "AND before->>'accountEndDate' = after->>'accountEndDate' AND after->>'nationalEndDateCeiling' = @date",
            ("user", target), ("date", Iso(Today.AddDays(50)))) == 1 ? "audited" : null);

        // À la création aussi, selon son auteur.
        var bounded = await CreateDatedAsync(national, institution);
        await ShouldDateAsync(admin, bounded, Today.AddDays(21), 403);
        var free = await CreateDatedAsync(admin, institution);
        await ShouldDateAsync(admin, free, Today.AddDays(21), 200);
    }

    [Fact]
    public async Task Null_character_is_refused_as_invalid_input()
    {
        var institution = await api.InstitutionAsync();
        using var national = await api.NationalAsync();
        using var reader = await api.ReaderAsync();
        var profiles = await api.ScalarAsync("SELECT count(*) FROM access.user_profile");

        using var displayName = await national.Client.PostAsJsonAsync(
            Users, new { email = NewEmail(), displayName = "a\0b", roleAssignments = new[] { Grant(Role.Reader) } }, Ct);
        using var nested = await national.Client.PostAsJsonAsync(Users, NewUser(NewEmail(), Grant("reader\0")), Ct);
        using var profile = await reader.Client.PatchAsJsonAsync(Me, new { displayName = "a\0b" }, Ct);
        using var request = await reader.Client.PostAsJsonAsync(
            MyRequests, new { institutionId = institution.Id, status = "student", comment = "a\0b" }, Ct);
        using var utf16 = await reader.Client.PatchAsync(
            Me, new StringContent("""{"displayName":"a\u0000b"}""", Encoding.Unicode, "application/json"), Ct);
        using var search = await national.Client.GetAsync(Users + "?q=a%00b", Ct);

        // Chaîne indécodable placée avant U+0000 (REV-01-036) : l'examen ne s'arrête pas.
        using var surrogate = await reader.Client.PatchAsync(
            Me, Json("""{"x":"\ud800","displayName":"a\u0000b"}"""), Ct);
        using var surrogateName = await reader.Client.PatchAsync(Me, Json("""{"\ud800":1}"""), Ct);
        foreach (var charset in new[] { "utf-7", "foo" })
        {
            using var content = Json("""{"displayName":"Nom Fictif"}""");
            content.Headers.ContentType!.CharSet = charset;
            using var unsupported = await reader.Client.PatchAsync(Me, content, Ct);
            await ReadAsync(unsupported, 415, "request.invalid");
        }

        await ShouldNameAsync(surrogate, "x");
        await ShouldNameAsync(surrogateName, "body");
        await ShouldNameAsync(displayName, "displayName");
        await ShouldNameAsync(nested, "roleAssignments[0].role");
        await ShouldNameAsync(profile, "displayName");
        await ShouldNameAsync(request, "comment");
        await ShouldNameAsync(utf16, "displayName");
        // listUsers ne déclare pas de 422.
        await ReadAsync(search, 400, "request.invalid");
        (await api.ScalarAsync("SELECT count(*) FROM access.user_profile")).ShouldBe(profiles);
    }

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    private static async Task ShouldNameAsync(HttpResponseMessage response, string field) =>
        (await ReadAsync(response, 422, "validation.failed")).GetProperty("errors")
            .TryGetProperty(field, out _).ShouldBeTrue(field);

    private static async Task ShouldUpdateAsync(Actor actor, Guid userId, string status, int expected)
    {
        using var response = await UpdateAsync(actor.Client, userId, new { status });
        await ReadAsync(response, expected, expected == 403 ? "access.denied" : null);
    }

    private static async Task ShouldDateAsync(Actor actor, Guid userId, DateOnly date, int expected)
    {
        using var response = await UpdateAsync(actor.Client, userId, new { accountEndDate = date });
        await ReadAsync(response, expected, expected == 403 ? "access.denied" : null);
    }

    private static async Task<Guid> CreateDatedAsync(Actor actor, Institution institution)
    {
        using var response = await actor.Client.PostAsJsonAsync(
            Users,
            new
            {
                email = NewEmail(),
                displayName = "Compte Fictif",
                accountEndDate = Today.AddDays(20),
                roleAssignments = new[] { Grant(Role.LibraryManager, institution.Id) },
            },
            Ct);
        return (await ReadAsync(response, 201)).GetProperty("id").GetGuid();
    }

    private static async Task<bool> ReservedAsync(Actor actor, Guid userId) =>
        (await GetUserAsync(actor.Client, userId)).User.GetProperty("statusReservedToNational").GetBoolean();

    private static async Task<Guid> ProviderAsync(Actor national, Institution institution)
    {
        using var response = await national.Client.PostAsJsonAsync(
            Users,
            new
            {
                email = NewEmail(),
                displayName = "Prestataire Fictif",
                providerCompany = Company,
                accountEndDate = Today.AddDays(30),
                roleAssignments = new[] { Grant(Role.DigitizationProvider, institution.Id) },
            },
            Ct);
        return (await ReadAsync(response, 201)).GetProperty("id").GetGuid();
    }

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
}
