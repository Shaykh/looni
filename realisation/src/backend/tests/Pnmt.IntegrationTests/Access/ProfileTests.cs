using System.Net.Http.Json;
using System.Text.Json;
using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

using static Pnmt.IntegrationTests.Access.AccessApiFixture;

namespace Pnmt.IntegrationTests.Access;

/// <summary>Affiliation automatique, affiliation implicite et profil (US-008, US-013).</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class ProfileTests(AccessApiFixture api) : IClassFixture<AccessApiFixture>
{
    private const string AffiliationCount = "SELECT count(*) FROM access.affiliation WHERE user_id = @user";
    private const string RowVersion = "SELECT xmin::text::bigint FROM access.user_profile WHERE id = @user";

    // H1, calculée ici indépendamment du code.
    private static string ExpectedEndDate
    {
        get
        {
            var today = DateTime.UtcNow;
            return $"{(today.Month >= 9 ? today.Year + 1 : today.Year)}-10-31";
        }
    }

    [Fact]
    public async Task US008_Institutional_email_gives_a_student_affiliation()
    {
        var institution = await api.InstitutionAsync();
        var domain = await api.DeclareDomainAsync(institution.Id);
        using var client = api.SignIn(Guid.NewGuid().ToString(), $"{Guid.NewGuid():N}@{domain.ToUpperInvariant()}");

        var profile = await GetAsync(client);

        var userId = profile.GetProperty("id").GetGuid();
        profile.GetProperty("roles").EnumerateArray().Select(r => r.GetProperty("role").GetString())
            .ShouldBe(["reader", "depositor"], ignoreOrder: true);
        var affiliation = profile.GetProperty("affiliations").EnumerateArray().ShouldHaveSingleItem();
        affiliation.GetProperty("institutionId").GetGuid().ShouldBe(institution.Id);
        affiliation.GetProperty("status").GetString().ShouldBe("student");
        affiliation.GetProperty("source").GetString().ShouldBe("email_domain");
        affiliation.GetProperty("endDate").GetString().ShouldBe(ExpectedEndDate);
        api.Events.Of<AffiliationChangedV1>().ShouldContain(
            new AffiliationChangedV1(userId, institution.Id, "granted", "email_domain"));
        await api.ShouldBeAuditedAsync("access.automatic-affiliation", "success", userId);
        (await api.ScalarAsync(
            "SELECT count(*) FROM access.user_profile WHERE id = @user AND last_login_at IS NOT NULL", ("user", userId)))
            .ShouldBe(1);
    }

    [Fact]
    public async Task US008_Other_email_gives_no_affiliation()
    {
        using var client = api.SignIn(Guid.NewGuid().ToString(), NewEmail());

        var profile = await GetAsync(client);

        profile.GetProperty("affiliations").GetArrayLength().ShouldBe(0);
        (await api.ScalarAsync(AffiliationCount, ("user", profile.GetProperty("id").GetGuid()))).ShouldBe(0);
    }

    [Fact]
    public async Task US008_Same_authentication_writes_nothing_and_a_new_one_adds_nothing()
    {
        var institution = await api.InstitutionAsync();
        var domain = await api.DeclareDomainAsync(institution.Id);
        var subject = Guid.NewGuid().ToString();
        var email = $"{Guid.NewGuid():N}@{domain}";
        var authenticatedAt = DateTimeOffset.UtcNow.AddMinutes(-30);
        using var client = api.SignIn(subject, email, authenticatedAt);
        var userId = (await GetAsync(client)).GetProperty("id").GetGuid();
        var version = await api.ScalarAsync(RowVersion, ("user", userId));

        await GetAsync(client);
        using var older = api.SignIn(subject, email, authenticatedAt.AddMinutes(-5));
        await GetAsync(older);
        (await api.ScalarAsync(RowVersion, ("user", userId))).ShouldBe(version);

        using var renewed = api.SignIn(subject, email, authenticatedAt.AddMinutes(10));
        await GetAsync(renewed);

        (await api.ScalarAsync(RowVersion, ("user", userId))).ShouldNotBe(version);
        (await api.ScalarAsync(AffiliationCount, ("user", userId))).ShouldBe(1);
        api.Events.Of<AffiliationChangedV1>().Count(e => e.UserId == userId).ShouldBe(1);
    }

    [Fact]
    public async Task US008_Simultaneous_first_sign_ins_give_one_affiliation()
    {
        var institution = await api.InstitutionAsync();
        var domain = await api.DeclareDomainAsync(institution.Id);
        var subject = Guid.NewGuid().ToString();
        var email = $"{Guid.NewGuid():N}@{domain}";
        var now = DateTimeOffset.UtcNow;
        var clients = Enumerable.Range(0, 10).Select(i => api.SignIn(subject, email, now.AddSeconds(-(i % 3)))).ToArray();

        var profiles = await Task.WhenAll(clients.Select(GetAsync));

        var userId = profiles[0].GetProperty("id").GetGuid();
        (await api.ScalarAsync(AffiliationCount, ("user", userId))).ShouldBe(1);
        api.Events.Of<AffiliationChangedV1>().Count(e => e.UserId == userId).ShouldBe(1);
        await api.ShouldBeAuditedAsync("access.automatic-affiliation", "success", userId);
        foreach (var client in clients)
        {
            client.Dispose();
        }
    }

    [Fact]
    public async Task US008_Expired_automatic_affiliation_is_renewed_when_the_holder_returns()
    {
        var institution = await api.InstitutionAsync();
        var domain = await api.DeclareDomainAsync(institution.Id);
        var subject = Guid.NewGuid().ToString();
        var email = $"{Guid.NewGuid():N}@{domain}";
        using var first = api.SignIn(subject, email, DateTimeOffset.UtcNow.AddHours(-1));
        var userId = (await GetAsync(first)).GetProperty("id").GetGuid();
        await api.SqlAsync(
            $"UPDATE access.affiliation SET end_date = current_date - 1, status = 'staff' WHERE user_id = '{userId}'");

        using var returning = api.SignIn(subject, email);
        var affiliation = (await GetAsync(returning)).GetProperty("affiliations").EnumerateArray().ShouldHaveSingleItem();

        affiliation.GetProperty("status").GetString().ShouldBe("staff");
        affiliation.GetProperty("endDate").GetString().ShouldBe(ExpectedEndDate);
        (await api.ScalarAsync(AffiliationCount, ("user", userId))).ShouldBe(1);
        api.Events.Of<AffiliationChangedV1>().Count(e => e.UserId == userId).ShouldBe(2);
    }

    [Fact]
    public async Task US008_Unverified_email_or_suspended_account_gets_no_affiliation()
    {
        var institution = await api.InstitutionAsync();
        var domain = await api.DeclareDomainAsync(institution.Id);
        var email = $"{Guid.NewGuid():N}@{domain}";
        using var unverified = api.SignIn(Guid.NewGuid().ToString(), email, emailVerified: false);
        using var refused = await unverified.GetAsync(Me, Ct);
        await ReadAsync(refused, 403, "access.denied");

        using var suspended = await api.ReaderAsync();
        await api.SqlAsync($"UPDATE access.user_profile SET status = 'suspended' WHERE id = '{suspended.UserId}'");
        using var holder = api.SignIn(suspended.Subject, $"{Guid.NewGuid():N}@{domain}");
        using var me = await holder.GetAsync(Me, Ct);

        // Compte suspendu : aucun rôle, donc aucun profil consultable.
        await ReadAsync(me, 403, "access.denied");
        (await api.ScalarAsync(
            "SELECT count(*) FROM access.affiliation WHERE institution_id = @unit", ("unit", institution.Id))).ShouldBe(0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task US007_A_pre_created_account_records_its_authentication(bool emailVerified)
    {
        using var account = await api.ReaderAsync();
        var authenticatedAt = DateTimeOffset.UtcNow.AddMinutes(-1);
        using var client = api.SignIn(account.Subject, NewEmail(), authenticatedAt, emailVerified);

        await GetAsync(client);

        (await api.ScalarAsync(
            "SELECT count(*) FROM access.user_profile WHERE id = @user AND extract(epoch FROM last_login_at)::bigint = @at",
            ("user", account.UserId), ("at", authenticatedAt.ToUnixTimeSeconds()))).ShouldBe(1);
    }

    [Fact]
    public async Task US013_Management_role_gives_an_implicit_affiliation_that_is_not_stored()
    {
        var institution = await api.InstitutionAsync();
        var other = await api.InstitutionAsync();
        using var national = await api.NationalAsync();
        using var validator = await api.ActorAsync(
            new SubjectAssignment(Role.Reader, ScopeUnitId: null),
            new SubjectAssignment(Role.Validator, institution.Department),
            new SubjectAssignment(Role.LibraryManager, institution.Ufr),
            new SubjectAssignment(Role.Depositor, other.Id),
            new SubjectAssignment(Role.DigitizationProvider, other.Id));

        var profile = await GetAsync(validator.Client);

        var affiliation = profile.GetProperty("affiliations").EnumerateArray().ShouldHaveSingleItem();
        affiliation.GetProperty("institutionId").GetGuid().ShouldBe(institution.Id);
        affiliation.GetProperty("source").GetString().ShouldBe("role");
        affiliation.GetProperty("status").GetString().ShouldBe("staff");
        affiliation.TryGetProperty("id", out _).ShouldBeFalse();
        var (user, _) = await GetUserAsync(national.Client, validator.UserId);
        user.GetProperty("affiliations").EnumerateArray().ShouldHaveSingleItem().GetProperty("source").GetString()
            .ShouldBe("role");
        (await api.ScalarAsync(AffiliationCount, ("user", validator.UserId))).ShouldBe(0);

        await api.SqlAsync(
            $"UPDATE access.role_assignment SET end_date = current_date - 1 WHERE user_id = '{validator.UserId}' AND role IN ('validator', 'library-manager')");
        (await GetUserAsync(national.Client, validator.UserId)).User.GetProperty("affiliations").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task US013_Profile_shows_roles_affiliations_and_requests()
    {
        var institution = await api.InstitutionAsync();
        var other = await api.InstitutionAsync();
        using var user = await api.ActorAsync(
            new SubjectAssignment(Role.Reader, ScopeUnitId: null),
            new SubjectAssignment(Role.Depositor, institution.Ufr));
        using var stranger = await api.ReaderAsync();
        await api.AffiliateAsync(user.UserId, institution.Id);
        using var requested = await user.Client.PostAsJsonAsync(MyRequests, new { institutionId = other.Id, status = "alumni" }, Ct);
        await ReadAsync(requested, 201);

        var profile = await GetAsync(user.Client);

        profile.GetProperty("id").GetGuid().ShouldBe(user.UserId);
        var depositor = profile.GetProperty("roles").EnumerateArray()
            .Single(r => string.Equals(r.GetProperty("role").GetString(), "depositor", StringComparison.Ordinal));
        depositor.GetProperty("scopeUnitId").GetGuid().ShouldBe(institution.Ufr);
        depositor.GetProperty("scopeUnitName").GetString().ShouldBe("UFR");
        profile.GetProperty("affiliations").EnumerateArray().ShouldHaveSingleItem()
            .GetProperty("institutionName").GetString().ShouldStartWith("Université");
        profile.GetProperty("affiliationRequests").EnumerateArray().ShouldHaveSingleItem()
            .GetProperty("status").GetString().ShouldBe("pending");
        profile.GetProperty("guestGrants").GetArrayLength().ShouldBe(0);
        profile.GetProperty("notificationPreferences").GetProperty("email").GetBoolean().ShouldBeTrue();

        var theirs = await GetAsync(stranger.Client);
        theirs.GetProperty("id").GetGuid().ShouldBe(stranger.UserId);
        theirs.GetProperty("affiliations").GetArrayLength().ShouldBe(0);
        theirs.GetProperty("affiliationRequests").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task US013_Display_name_and_optional_preferences_are_updated()
    {
        using var user = await api.ReaderAsync();

        using var response = await user.Client.PatchAsJsonAsync(
            Me, new { displayName = "Nom Fictif Modifié", notificationPreferences = new { email = false } }, Ct);

        var profile = await ReadAsync(response, 200);
        profile.GetProperty("displayName").GetString().ShouldBe("Nom Fictif Modifié");
        profile.GetProperty("notificationPreferences").GetProperty("email").GetBoolean().ShouldBeFalse();
        profile.GetProperty("notificationPreferences").GetProperty("inApp").GetBoolean().ShouldBeTrue();

        using var partial = await user.Client.PatchAsJsonAsync(Me, new { notificationPreferences = new { inApp = false } }, Ct);
        var after = await ReadAsync(partial, 200);
        after.GetProperty("displayName").GetString().ShouldBe("Nom Fictif Modifié");
        after.GetProperty("notificationPreferences").GetProperty("email").GetBoolean().ShouldBeFalse();

        using var blank = await user.Client.PatchAsJsonAsync(Me, new { displayName = " " }, Ct);
        using var tooLong = await user.Client.PatchAsJsonAsync(Me, new { displayName = new string('a', 201) }, Ct);
        await ReadAsync(blank, 422, "validation.failed");
        await ReadAsync(tooLong, 422, "validation.failed");
        await api.ShouldBeAuditedAsync("access.update-my-profile", "success", user.UserId, count: 2);
        (await api.ScalarAsync(
            "SELECT count(*) FROM audit.audit_entry WHERE resource_id = @user AND after::text LIKE '%Fictif%'",
            ("user", user.UserId))).ShouldBe(0);
    }

    private static async Task<JsonElement> GetAsync(HttpClient client)
    {
        using var response = await client.GetAsync(Me, Ct);
        return await ReadAsync(response, 200);
    }
}
