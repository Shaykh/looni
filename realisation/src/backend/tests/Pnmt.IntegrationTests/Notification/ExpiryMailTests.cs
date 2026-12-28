using Pnmt.Infrastructure.Common.Scheduling;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Access;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

using static Pnmt.IntegrationTests.Notification.NotificationApiFixture;

namespace Pnmt.IntegrationTests.Notification;

/// <summary>Des traitements quotidiens jusqu'aux courriels reçus, sans événement fabriqué.</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class ExpiryMailTests(NotificationApiFixture api) : IClassFixture<NotificationApiFixture>
{
    [Fact]
    public async Task Expired_role_email_gives_the_end_date()
    {
        var institution = await api.InstitutionAsync();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var yesterday = today.AddDays(-1);
        var longAgo = today.AddYears(-3);
        var accountEnd = today.AddDays(30);
        using var validator = await ValidatorAsync(institution, yesterday);
        using var former = await ValidatorAsync(institution, longAgo);
        await api.SqlAsync($"UPDATE access.user_profile SET status = 'disabled' WHERE id = '{former.UserId}'");
        using var provider = await api.ActorAsync(
            new SubjectAssignment(Role.Reader, ScopeUnitId: null),
            new SubjectAssignment(Role.DigitizationProvider, institution.Id));
        await api.SqlAsync(
            "UPDATE access.user_profile SET provider_company = 'Société Fictive', "
            + $"account_end_date = '{accountEnd:yyyy-MM-dd}' WHERE id = '{provider.UserId}'");

        // Au démarrage, le worker exécute les tâches qui n'ont pas encore tourné ; puis une seconde exécution.
        var worker = api.StartWorker("background");
        const string Marked = "SELECT count(*) FROM access.scheduled_job WHERE name = 'expired-accounts'";
        await Poll.UntilNotNullAsync(async () => await api.ScalarAsync(Marked) == 1 ? "run" : null);
        await api.SqlAsync("DELETE FROM access.scheduled_job WHERE name = 'expired-accounts'");
        (await JobsApiFixture.Job(worker, "expired-accounts").RunDueAsync(AccessApiFixture.Ct))
            .ShouldBe(DailyJobOutcome.Completed);

        foreach (var (actor, end) in new[] { (validator, yesterday), (former, longAgo) })
        {
            var revoked = (await api.SettledMailsToAsync(AddressOf(actor))).ShouldHaveSingleItem();
            revoked.Subject.ShouldBe("PNMT : un rôle vous a été retiré");
            revoked.Body.ShouldContain(
                "Le rôle « Validateur » vous a été retiré sur « UFR ».\nMotif : échéance atteinte.\n"
                + $"Dernier jour de validité : {end:dd'/'MM'/'yyyy}.");
        }

        var warned = (await api.SettledMailsToAsync(AddressOf(provider))).ShouldHaveSingleItem();
        warned.Subject.ShouldBe("PNMT : votre compte prestataire arrive à échéance");
        warned.Body.ShouldContain(
            $"Votre compte prestataire prend fin le {accountEnd:dd'/'MM'/'yyyy} : à partir de cette date, il n'ouvre "
            + $"plus aucun droit. Dernier jour de validité du compte : {accountEnd.AddDays(-1):dd'/'MM'/'yyyy}.");
    }

    private async Task<Actor> ValidatorAsync(Institution institution, DateOnly endDate)
    {
        var actor = await api.ActorAsync(
            new SubjectAssignment(Role.Reader, ScopeUnitId: null),
            new SubjectAssignment(Role.Validator, institution.Ufr));
        await api.SqlAsync(
            $"UPDATE access.role_assignment SET end_date = '{endDate:yyyy-MM-dd}' "
            + $"WHERE user_id = '{actor.UserId}' AND role = '{Role.Validator}'");
        return actor;
    }
}
