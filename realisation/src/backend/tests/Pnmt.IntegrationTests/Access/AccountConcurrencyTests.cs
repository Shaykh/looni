using System.Net.Http.Json;
using System.Text.Json;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;
using static Pnmt.IntegrationTests.Access.AccessApiFixture;

namespace Pnmt.IntegrationTests.Access;

/// <summary>Requêtes réellement simultanées sur un même compte (REV-01-034 et 035).</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class AccountConcurrencyTests(AccessApiFixture api) : IClassFixture<AccessApiFixture>
{
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Theory]
    [InlineData("accountEndDate")]
    [InlineData("providerCompany")]
    public async Task RG023_A_provider_keeps_its_end_date_and_company_under_concurrency(string erased)
    {
        var institution = await api.InstitutionAsync();
        using var first = await api.NationalAsync();
        using var second = await api.NationalAsync();
        using var created = await first.Client.PostAsJsonAsync(
            Users,
            new
            {
                email = NewEmail(),
                displayName = "Compte Fictif",
                providerCompany = "Société Fictive",
                accountEndDate = Today.AddDays(30),
                roleAssignments = new[] { Grant(Role.Reader) },
            },
            Ct);
        var userId = (await ReadAsync(created, 201)).GetProperty("id").GetGuid();
        var (_, etag) = await GetUserAsync(second.Client, userId);
        object removal = string.Equals(erased, "accountEndDate", StringComparison.Ordinal)
            ? new { accountEndDate = (DateOnly?)null }
            : new { providerCompany = "" };

        await using var gate = await GateAsync("INSERT", "access.role_assignment");
        var (assigned, updated) = await gate.RaceAsync(
            () => first.Client.PostAsJsonAsync(
                Assignments(userId), Grant(Role.DigitizationProvider, institution.Id), Ct),
            () => PatchAsync(second.Client, userId, removal, etag));

        using (assigned)
        using (updated)
        {
            await ReadAsync(assigned, 201);
            (await ReadAsync(updated, 422, "validation.failed")).GetProperty("errors")
                .TryGetProperty(erased, out _).ShouldBeTrue();
        }

        (await api.ScalarAsync(
            "SELECT count(*) FROM access.user_profile WHERE id = @user AND account_end_date IS NOT NULL AND provider_company <> ''",
            ("user", userId))).ShouldBe(1);
    }

    [Fact]
    public async Task RG035_A_sign_in_does_not_overwrite_an_end_date_being_brought_forward()
    {
        var institution = await api.InstitutionAsync();
        var domain = await api.DeclareDomainAsync(institution.Id);
        var subject = Guid.NewGuid().ToString();
        var email = $"{Guid.NewGuid():N}@{domain}";
        using var admin = await api.InstitutionAdminAsync(institution);
        using var first = api.SignIn(subject, email, DateTimeOffset.UtcNow.AddHours(-3));
        var (userId, affiliation) = await ProfileAsync(first);
        // Échéance antérieure à l'échéance automatique : la prochaine connexion la renouvelle.
        await api.SqlAsync($"UPDATE access.affiliation SET end_date = current_date + 10 WHERE id = '{affiliation}'");
        using var next = api.SignIn(subject, email, DateTimeOffset.UtcNow.AddHours(-2));

        await using var gate = await GateAsync("UPDATE", "access.affiliation");
        var (signedIn, advanced) = await gate.RaceAsync(
            () => next.GetAsync(Me, Ct),
            () => UpdateAffiliationAsync(admin, userId, affiliation, Today.AddDays(1)));

        using (signedIn)
        using (advanced)
        {
            await ReadAsync(signedIn, 200);
            await ReadAsync(advanced, 200);
        }

        await ShouldEndOnAsync(affiliation, Today.AddDays(1));
    }

    [Fact]
    public async Task RG035_An_approval_does_not_overwrite_a_concurrent_update()
    {
        var institution = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var colleague = await api.InstitutionAdminAsync(institution);
        using var holder = await api.ReaderAsync();
        using var approved = await DecideAsync(admin, await SubmitAsync(holder, institution.Id), Today.AddYears(1));
        await ReadAsync(approved, 200);
        var (_, affiliation) = await ProfileAsync(holder.Client);
        var again = await SubmitAsync(holder, institution.Id);

        await using var gate = await GateAsync("UPDATE", "access.affiliation");
        var (decided, updated) = await gate.RaceAsync(
            () => DecideAsync(admin, again, Today.AddYears(2)),
            () => UpdateAffiliationAsync(colleague, holder.UserId, affiliation, Today.AddDays(30)));

        using (decided)
        using (updated)
        {
            await ReadAsync(decided, 200);
            await ReadAsync(updated, 200);
        }

        await ShouldEndOnAsync(affiliation, Today.AddDays(30));
    }

    private Task<StatementGate> GateAsync(string operation, string table) =>
        StatementGate.CloseAsync(api.Settings["ConnectionStrings:Pnmt"]!, operation, table);

    private static async Task<(Guid UserId, Guid Affiliation)> ProfileAsync(HttpClient client)
    {
        using var response = await client.GetAsync(Me, Ct);
        var profile = await ReadAsync(response, 200);
        return (profile.GetProperty("id").GetGuid(), profile.GetProperty("affiliations")[0].GetProperty("id").GetGuid());
    }

    private static async Task<Guid> SubmitAsync(Actor actor, Guid institutionId)
    {
        using var response = await actor.Client.PostAsJsonAsync(
            MyRequests, new { institutionId, status = "student" }, Ct);
        return (await ReadAsync(response, 201)).GetProperty("id").GetGuid();
    }

    private static Task<HttpResponseMessage> DecideAsync(Actor actor, Guid requestId, DateOnly endDate) =>
        actor.Client.PostAsJsonAsync($"{Requests}/{requestId}/decision", new { decision = "approve", endDate }, Ct);

    private static Task<HttpResponseMessage> UpdateAffiliationAsync(
        Actor actor, Guid userId, Guid affiliationId, DateOnly endDate) =>
        actor.Client.PatchAsJsonAsync($"{Users}/{userId}/affiliations/{affiliationId}", new { endDate, reason = "Motif" }, Ct);

    private async Task ShouldEndOnAsync(Guid affiliationId, DateOnly endDate) =>
        (await api.ScalarAsync(
            "SELECT count(*) FROM access.affiliation WHERE id = @id AND end_date = @end",
            ("id", affiliationId), ("end", endDate))).ShouldBe(1);
}
