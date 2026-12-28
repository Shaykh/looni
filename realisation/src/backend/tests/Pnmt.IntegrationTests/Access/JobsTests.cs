using System.Globalization;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Access.Domain.Affiliations;
using Pnmt.Access.Infrastructure;
using Pnmt.Infrastructure.Common.Scheduling;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

using static Pnmt.IntegrationTests.Access.AccessApiFixture;

namespace Pnmt.IntegrationTests.Access;

/// <summary>Traitements d'échéance (D10 ; RG-023, RG-038, RG-039).</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class JobsTests : IClassFixture<JobsApiFixture>
{
    private const string Company = "Entreprise Fictive";
    private const string ProviderAccounts = "access.expire-provider-account";

    private readonly JobsApiFixture api;
    private readonly DateOnly today;

    public JobsTests(JobsApiFixture api)
    {
        this.api = api;
        today = api.ResetClock();
        api.Identity.Unreachable = false;
        api.WorkerIdentity.Unreachable = false;
    }

    // ----- Comptes prestataires (RG-023) -----

    [Fact]
    public async Task US014_Expired_provider_account_is_disabled()
    {
        var institution = await api.InstitutionAsync();
        using var provider = await ProviderAsync(institution, endDate: today.AddDays(1));
        using var before = await RequestAffiliationAsync(provider, institution.Id);
        await ReadAsync(before, 201);

        // La veille : rien.
        await api.RunJobsAsync();
        (await StatusAsync(provider.UserId)).ShouldBe("active");

        api.Clock.SetTo(today.AddDays(1), 12);
        await api.RunJobsAsync();

        (await StatusAsync(provider.UserId)).ShouldBe("disabled");
        (await LiftableAsync(provider.UserId)).ShouldBeFalse();
        await Poll.UntilNotNullAsync(() => Task.FromResult(
            api.WorkerIdentity.Accounts.TryGetValue(provider.Subject, out var account)
                && !account.Enabled && account.SessionsEnded == 1 ? "synced" : null));
        var other = await api.InstitutionAsync();
        using var after = await RequestAffiliationAsync(provider, other.Id);
        await ReadAsync(after, 403);
        await api.ShouldBeAuditedBySystemAsync(ProviderAccounts, provider.UserId);

        // Rejeu et lendemain : sans effet.
        await api.RunJobsAsync();
        api.Clock.SetTo(today.AddDays(2), 12);
        await api.RunJobsAsync();
        (await api.SystemEntriesAsync(ProviderAccounts, provider.UserId)).ShouldBe(1);
        api.WorkerIdentity.Accounts[provider.Subject].SessionsEnded.ShouldBe(1);
    }

    [Fact]
    public async Task A_suspended_provider_is_disabled_and_only_a_national_admin_lifts_it()
    {
        var institution = await api.InstitutionAsync();
        using var provider = await ProviderAsync(institution, endDate: today.AddDays(5));
        using var admin = await api.InstitutionAdminAsync(institution);
        using var suspended = await UpdateAsync(admin.Client, provider.UserId, new { status = "suspended" });
        await ReadAsync(suspended, 200);
        (await LiftableAsync(provider.UserId)).ShouldBeTrue();

        api.Clock.SetTo(today.AddDays(5), 12);
        await api.RunJobsAsync();

        (await StatusAsync(provider.UserId)).ShouldBe("disabled");
        (await LiftableAsync(provider.UserId)).ShouldBeFalse();
        using var lifted = await UpdateAsync(admin.Client, provider.UserId, new { status = "active" });
        await ReadAsync(lifted, 403);
    }

    [Fact]
    public async Task An_already_disabled_provider_is_left_untouched()
    {
        var institution = await api.InstitutionAsync();
        using var provider = await ProviderAsync(institution, endDate: today);
        await api.SqlAsync(
            $"UPDATE access.user_profile SET status = 'disabled', status_liftable_by_institution = true WHERE id = '{provider.UserId}'");

        await api.RunJobsAsync();

        (await LiftableAsync(provider.UserId)).ShouldBeTrue();
        (await api.SystemEntriesAsync(ProviderAccounts, provider.UserId)).ShouldBe(0);
    }

    [Fact]
    public async Task An_unreachable_identity_provider_does_not_stop_the_other_accounts()
    {
        var institution = await api.InstitutionAsync();
        using var first = await ProviderAsync(institution, endDate: today);
        using var second = await ProviderAsync(institution, endDate: today);
        api.WorkerIdentity.Unreachable = true;

        await api.RunJobsAsync();

        (await StatusAsync(first.UserId)).ShouldBe("disabled");
        (await StatusAsync(second.UserId)).ShouldBe("disabled");

        // La recopie reste due : message durable, repris par la politique de la messagerie (D3).
        api.WorkerIdentity.Unreachable = false;
    }

    [Fact]
    public async Task A_failing_item_is_isolated_and_retried_without_marking_the_day()
    {
        var institution = await api.InstitutionAsync();
        using var broken = await ProviderAsync(institution, endDate: today);
        using var healthy = await ProviderAsync(institution, endDate: today);
        await using (await BrokenRowAsync(broken.UserId))
        {
            await api.ForgetRunsAsync();

            var outcome = await api.RunAsync(JobsApiFixture.Job(api.Worker, "expired-accounts"));

            outcome.ShouldBe(DailyJobOutcome.Failed);
            (await StatusAsync(healthy.UserId)).ShouldBe("disabled");
            (await StatusAsync(broken.UserId)).ShouldBe("active");
            (await api.ScalarAsync("SELECT count(*) FROM access.scheduled_job WHERE name = 'expired-accounts'"))
                .ShouldBe(0);
        }

        (await api.RunAsync(JobsApiFixture.Job(api.Worker, "expired-accounts"))).ShouldBe(DailyJobOutcome.Completed);
        (await StatusAsync(broken.UserId)).ShouldBe("disabled");
    }

    [Fact]
    public async Task A_failed_run_is_retried_by_the_host_which_keeps_running()
    {
        var institution = await api.InstitutionAsync();
        using var provider = await ProviderAsync(institution, endDate: today);
        var broken = await BrokenRowAsync(provider.UserId);
        IServiceProvider? worker = null;
        try
        {
            api.Clock.CompressLongDelays = true;
            await api.ForgetRunsAsync();
            worker = api.StartWorker("background");
            await Poll.UntilNotNullAsync(async () => await api.MarkedJobsAsync() >= 3 ? "others" : null);
            // L'échec doit avoir eu lieu avant la réparation : sinon une première exécution suffirait.
            await Poll.UntilNotNullAsync(async () => await api.ScalarAsync(
                "SELECT count(*) FROM audit.audit_entry WHERE action = 'access.expire-provider-account' "
                + "AND resource_id = @id AND outcome = 'failed'",
                ("id", provider.UserId)) > 0 ? "failed once" : null);
            (await StatusAsync(provider.UserId)).ShouldBe("active");

            await broken.DisposeAsync();

            await Poll.UntilNotNullAsync(async () =>
                string.Equals(await StatusAsync(provider.UserId), "disabled", StringComparison.Ordinal) ? "retried" : null);
            await Poll.UntilNotNullAsync(async () => await api.MarkedJobsAsync() == 4 ? "marked" : null);
        }
        finally
        {
            api.Clock.CompressLongDelays = false;
            if (worker is not null)
            {
                await api.StopWorkerAsync(worker);
            }
        }
    }

    [Fact]
    public async Task Retries_of_a_failing_job_are_spaced_and_never_pass_the_next_deadline()
    {
        var quarter = TimeSpan.FromMinutes(15);
        var hour = TimeSpan.FromHours(1);
        var fourHours = TimeSpan.FromHours(4);
        var clock = new SteppedClock(new DateTimeOffset(today.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Utc)));
        using var job = new ProbeJob(
            api.Worker.GetRequiredService<IConfiguration>(),
            api.Worker.GetRequiredService<IHostApplicationLifetime>(),
            clock)
        {
            Failures = 1,
        };

        async Task<TimeSpan> NextAsync()
        {
            clock.Elapse();
            return await clock.NextDelayAsync(Ct);
        }

        await job.StartAsync(Ct);
        try
        {
            (await clock.NextDelayAsync(Ct)).ShouldBe(quarter);
            (await NextAsync()).ShouldBe(hour);
            (await NextAsync()).ShouldBe(fourHours);
            (await NextAsync()).ShouldBe(fourHours);
            // 21 h 15 : quatre heures dépasseraient l'échéance de 01:00.
            (await NextAsync()).ShouldBe(new TimeSpan(3, 45, 0));
            // Nouvelle échéance : le compte repart de zéro.
            (await NextAsync()).ShouldBe(quarter);
            (await NextAsync()).ShouldBe(hour);

            // Une autre instance tient le verrou : 15 minutes, sans compter comme un échec.
            await using (var other = new NpgsqlConnection(api.Settings["ConnectionStrings:Pnmt"]))
            {
                await other.OpenAsync(Ct);
                await using var take = new NpgsqlCommand(
                    "SELECT pg_advisory_lock(hashtextextended('access.scheduled_job:probe', 0))", other);
                await take.ExecuteNonQueryAsync(Ct);
                (await NextAsync()).ShouldBe(quarter);
                await using var release = new NpgsqlCommand("SELECT pg_advisory_unlock_all()", other);
                await release.ExecuteNonQueryAsync(Ct);
            }

            (await NextAsync()).ShouldBe(fourHours);

            // Succès : attente de l'échéance suivante, puis le compte repart de zéro.
            job.Failures = 0;
            var untilDeadline = await NextAsync();
            (clock.GetUtcNow() + untilDeadline).TimeOfDay.ShouldBe(DailyJob.RunAt);
            job.Failures = 1;
            (await NextAsync()).ShouldBe(quarter);
        }
        finally
        {
            await job.StopAsync(CancellationToken.None);
            await api.SqlAsync($"DELETE FROM access.scheduled_job WHERE name = '{ProbeJob.JobName}'");
        }
    }

    // ----- Affectations échues -----

    [Fact]
    public async Task An_expired_assignment_is_revoked_once_and_can_be_granted_again()
    {
        var institution = await api.InstitutionAsync();
        using var national = await api.NationalAsync();
        using var holder = await api.ActorAsync(
            new SubjectAssignment(Role.Reader, ScopeUnitId: null),
            new SubjectAssignment(Role.Validator, institution.Id));
        var assignment = await AssignmentAsync(holder.UserId, Role.Validator, endDate: today);

        // Dernier jour de validité : rien.
        await api.RunJobsAsync();
        (await RevokedAsync(assignment)).ShouldBeFalse();
        using var conflict = await national.Client.PostAsJsonAsync(
            Assignments(holder.UserId), Grant(Role.Validator, institution.Id), Ct);
        await ReadAsync(conflict, 409);

        api.Clock.SetTo(today.AddDays(1), 12);
        await api.RunJobsAsync();
        await api.RunJobsAsync();

        (await RevokedAsync(assignment)).ShouldBeTrue();
        api.Events.Of<RoleRevokedV1>().Where(e => e.AssignmentId == assignment)
            .ShouldBe([new RoleRevokedV1(assignment, holder.UserId, Role.Validator, "expired", today)]);
        await api.ShouldBeAuditedBySystemAsync("access.expire-role-assignment", assignment);
        await Poll.UntilNotNullAsync(() => Task.FromResult(
            api.WorkerIdentity.Accounts.TryGetValue(holder.Subject, out var account)
                && account.Roles.SequenceEqual([Role.Reader], StringComparer.Ordinal) ? "synced" : null));
        using var granted = await national.Client.PostAsJsonAsync(
            Assignments(holder.UserId), Grant(Role.Validator, institution.Id), Ct);
        await ReadAsync(granted, 201);
    }

    [Fact]
    public async Task A_provider_stays_protected_once_its_expired_role_is_revoked()
    {
        var institution = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var national = await api.NationalAsync();
        using var provider = await ProviderAsync(institution, endDate: today.AddDays(100));
        // Une affiliation le garde visible de l'administrateur une fois le rôle révoqué.
        await api.AffiliateAsync(provider.UserId, institution.Id);
        var assignment = await AssignmentAsync(provider.UserId, Role.DigitizationProvider, endDate: today.AddDays(-1));

        await api.RunJobsAsync();
        (await RevokedAsync(assignment)).ShouldBeTrue();

        using var company = await UpdateAsync(admin.Client, provider.UserId, new { providerCompany = "Autre" });
        await ReadAsync(company, 403);
        using var endDate = await UpdateAsync(admin.Client, provider.UserId, new { accountEndDate = today.AddDays(50) });
        await ReadAsync(endDate, 403);
        using var suspended = await UpdateAsync(admin.Client, provider.UserId, new { status = "suspended" });
        await ReadAsync(suspended, 200);
        var (user, _) = await GetUserAsync(admin.Client, provider.UserId);
        user.GetProperty("statusReservedToNational").GetBoolean().ShouldBeTrue();
        using var reactivated = await UpdateAsync(admin.Client, provider.UserId, new { status = "active" });
        await ReadAsync(reactivated, 403);

        // Le traitement désactive toujours ce compte à sa date de fin.
        api.Clock.SetTo(today.AddDays(100), 12);
        await api.RunJobsAsync();
        (await StatusAsync(provider.UserId)).ShouldBe("disabled");
    }

    [Fact]
    public async Task A_provider_role_revoked_by_hand_protects_nothing()
    {
        var institution = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var former = await ProviderAsync(institution, endDate: today.AddDays(100));
        await api.AffiliateAsync(former.UserId, institution.Id);
        await api.SqlAsync(
            $"UPDATE access.role_assignment SET revoked_at = now(), end_date = '{today:yyyy-MM-dd}' WHERE user_id = '{former.UserId}' AND role = 'digitization-provider'");

        using var endDate = await UpdateAsync(admin.Client, former.UserId, new { accountEndDate = today.AddDays(50) });

        await ReadAsync(endDate, 200);
    }

    // ----- Autres comptes échus -----

    [Fact]
    public async Task Another_expired_account_is_copied_to_the_identity_provider_once_per_end_date()
    {
        const string Action = "access.expire-account";
        using var reader = await api.ReaderAsync();
        await api.SetAccountEndDateAsync(reader.UserId, today.AddDays(1));
        await api.RunJobsAsync();
        (await api.SystemEntriesAsync(Action, reader.UserId)).ShouldBe(0);

        api.Clock.SetTo(today.AddDays(1), 12);
        await api.RunJobsAsync();
        await api.RunJobsAsync();

        (await StatusAsync(reader.UserId)).ShouldBe("active");
        await Poll.UntilNotNullAsync(() => Task.FromResult(
            api.WorkerIdentity.Accounts.TryGetValue(reader.Subject, out var account) && !account.Enabled
                ? "synced" : null));
        await api.ShouldBeAuditedBySystemAsync(Action, reader.UserId);

        await api.SetAccountEndDateAsync(reader.UserId, today.AddDays(3));
        api.Clock.SetTo(today.AddDays(3), 12);
        await api.RunJobsAsync();
        await api.ShouldBeAuditedBySystemAsync(Action, reader.UserId, count: 2);
    }

    // ----- Préavis de fin d'un compte prestataire (RG-023) -----

    [Fact]
    public async Task US014_Provider_expiry_notice_is_sent_once()
    {
        var institution = await api.InstitutionAsync();
        using var provider = await ProviderAsync(institution, endDate: today.AddDays(31));
        var (_, etag) = await GetUserAsync(await NationalClientAsync(), provider.UserId);

        // 31 jours : trop tôt.
        await api.RunJobsAsync();
        Notices(provider.UserId).ShouldBeEmpty();

        api.Clock.SetTo(today.AddDays(1), 12);
        await api.RunJobsAsync();
        await api.RunJobsAsync();

        Notices(provider.UserId).ShouldBe([new ProviderAccountExpiringV1(provider.UserId, today.AddDays(31))]);
        await api.ShouldBeAuditedBySystemAsync("access.notify-provider-expiry", provider.UserId);
        (await GetUserAsync(await NationalClientAsync(), provider.UserId)).ETag.ShouldBe(etag);

        // Date repoussée : le compte redevient éligible à 30 jours de la nouvelle date.
        await api.SetAccountEndDateAsync(provider.UserId, today.AddDays(90));
        await api.RunJobsAsync();
        Notices(provider.UserId).Count.ShouldBe(1);
        api.Clock.SetTo(today.AddDays(60), 12);
        await api.RunJobsAsync();
        await api.RunJobsAsync();
        Notices(provider.UserId).Select(e => e.EndDate).ShouldBe([today.AddDays(31), today.AddDays(90)]);

        // Date raccourcie à moins de 30 jours : préavis à l'exécution suivante.
        await api.SetAccountEndDateAsync(provider.UserId, today.AddDays(61));
        await api.RunJobsAsync();
        Notices(provider.UserId).Select(e => e.EndDate)
            .ShouldBe([today.AddDays(31), today.AddDays(90), today.AddDays(61)]);

        // Retour à une date déjà annoncée : pas de second préavis.
        await api.SetAccountEndDateAsync(provider.UserId, today.AddDays(90));
        await api.RunJobsAsync();
        Notices(provider.UserId).Count.ShouldBe(3);
    }

    [Fact]
    public async Task A_provider_whose_role_has_expired_is_still_warned_before_being_disabled()
    {
        var institution = await api.InstitutionAsync();
        var end = today.AddDays(10);
        using var holder = await ProviderAsync(institution, end);
        await AssignmentAsync(holder.UserId, Role.DigitizationProvider, today.AddDays(-1));

        // La première exécution révoque l'affectation échue ; la marque de préavis évite un second envoi.
        await api.RunJobsAsync();
        await api.RunJobsAsync();

        Notices(holder.UserId).ShouldBe([new ProviderAccountExpiringV1(holder.UserId, end)]);
    }

    [Fact]
    public async Task A_provider_role_already_revoked_at_expiry_still_announces_the_account_end()
    {
        var institution = await api.InstitutionAsync();
        var end = today.AddDays(40);
        using var holder = await ProviderAsync(institution, end);
        await AssignmentAsync(holder.UserId, Role.DigitizationProvider, today.AddDays(-1));
        await api.RunJobsAsync();
        Notices(holder.UserId).ShouldBeEmpty();

        api.Clock.SetTo(today.AddDays(10), 12);
        await api.RunJobsAsync();

        Notices(holder.UserId).ShouldBe([new ProviderAccountExpiringV1(holder.UserId, end)]);
    }

    [Fact]
    public async Task US014_Removing_the_end_date_ends_the_provider_status()
    {
        var institution = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var national = await api.NationalAsync();
        var end = today.AddDays(40);
        using var holder = await ProviderAsync(institution, end);
        await AssignmentAsync(holder.UserId, Role.DigitizationProvider, today.AddDays(-1));
        // Sans rôle en cours, seule une affiliation le laisse visible de l'administrateur d'établissement.
        await api.AffiliateAsync(holder.UserId, institution.Id);

        using var refused = await UpdateAsync(admin.Client, holder.UserId, new { accountEndDate = (DateOnly?)null });
        await ReadAsync(refused, 403);
        using var removed = await UpdateAsync(national.Client, holder.UserId, new { accountEndDate = (DateOnly?)null });
        (await ReadAsync(removed, 200)).GetProperty("statusReservedToNational").GetBoolean().ShouldBeFalse();
        await api.ShouldBeAuditedAsync("access.update-user", "success", national.UserId);
        (await api.ScalarAsync(
            "SELECT count(*) FROM audit.audit_entry WHERE resource_id = @id AND actor_user_id = @actor "
            + "AND before ->> 'providerEndedOn' IS NULL AND after ->> 'providerEndedOn' = @day",
            ("id", holder.UserId),
            ("actor", national.UserId),
            ("day", today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)))).ShouldBe(1);

        // Au-delà de la fenêtre du préavis puis de l'ancienne date de fin.
        foreach (var day in new[] { end.AddDays(-10), end.AddDays(1) })
        {
            api.Clock.SetTo(day, 12);
            await api.RunJobsAsync();
        }

        Notices(holder.UserId).ShouldBeEmpty();
        (await StatusAsync(holder.UserId)).ShouldBe("active");

        api.Clock.SetTo(today, 12);
        using var grant = await national.Client.PostAsJsonAsync(
            Assignments(holder.UserId), Grant(Role.DigitizationProvider, institution.Id), Ct);
        await ReadAsync(grant, 422);

        // Une date reposée ne le refait pas prestataire : ni préavis, ni désactivation.
        var later = today.AddDays(20);
        using var dated = await UpdateAsync(national.Client, holder.UserId, new { accountEndDate = later });
        (await ReadAsync(dated, 200)).GetProperty("statusReservedToNational").GetBoolean().ShouldBeFalse();
        await api.RunJobsAsync();
        Notices(holder.UserId).ShouldBeEmpty();

        // Une nouvelle attribution le refait prestataire, y compris après son échéance.
        using var again = await national.Client.PostAsJsonAsync(
            Assignments(holder.UserId), Grant(Role.DigitizationProvider, institution.Id, today), Ct);
        await ReadAsync(again, 201);
        api.Clock.SetTo(today.AddDays(1), 12);
        await api.RunJobsAsync();
        Notices(holder.UserId).ShouldBe([new ProviderAccountExpiringV1(holder.UserId, later)]);
        using var kept = await UpdateAsync(admin.Client, holder.UserId, new { accountEndDate = later.AddDays(1) });
        await ReadAsync(kept, 403);
    }

    [Fact]
    public async Task A_suspended_provider_is_noticed_like_an_active_one()
    {
        var institution = await api.InstitutionAsync();
        var end = today.AddDays(10);
        using var suspended = await ProviderAsync(institution, end);
        await api.SqlAsync($"UPDATE access.user_profile SET status = 'suspended' WHERE id = '{suspended.UserId}'");

        await api.RunJobsAsync();
        await api.RunJobsAsync();

        Notices(suspended.UserId).ShouldBe([new ProviderAccountExpiringV1(suspended.UserId, end)]);
    }

    [Fact]
    public async Task No_provider_notice_for_a_disabled_account_or_a_role_revoked_by_hand()
    {
        var institution = await api.InstitutionAsync();
        var end = today.AddDays(10);
        using var disabled = await ProviderAsync(institution, end);
        await api.SqlAsync($"UPDATE access.user_profile SET status = 'disabled' WHERE id = '{disabled.UserId}'");
        using var revokedRole = await ProviderAsync(institution, end);
        await api.SqlAsync($"UPDATE access.role_assignment SET revoked_at = now() WHERE user_id = '{revokedRole.UserId}'");
        using var reader = await api.ReaderAsync();
        await api.SetAccountEndDateAsync(reader.UserId, end);
        // Jour même de la fin : la date n'est plus à venir.
        using var ending = await ProviderAsync(institution, today);

        await api.RunJobsAsync();

        foreach (var actor in new[] { disabled, revokedRole, reader, ending })
        {
            Notices(actor.UserId).ShouldBeEmpty();
        }
    }

    // ----- Affiliations (RG-038) -----

    [Fact]
    public async Task US012_Expiry_notice_is_sent_once()
    {
        var institution = await api.InstitutionAsync();
        using var holder = await api.ReaderAsync();
        var id = await api.AddAffiliationAsync(holder.UserId, institution.Id, today.AddDays(31));

        await api.RunJobsAsync();
        Expiring(id).ShouldBeEmpty();

        api.Clock.SetTo(today.AddDays(1), 12);
        await api.RunJobsAsync();
        await api.RunJobsAsync();
        api.Clock.SetTo(today.AddDays(2), 12);
        await api.RunJobsAsync();

        Expiring(id).ShouldBe([new AffiliationExpiringV1(id, holder.UserId, institution.Id, today.AddDays(31))]);
        await api.ShouldBeAuditedBySystemAsync("access.notify-affiliation-expiry", id);

        // Le dernier jour, l'affiliation vaut encore ; le lendemain, elle est échue, une seule fois.
        api.Clock.SetTo(today.AddDays(31), 12);
        await api.RunJobsAsync();
        Changes(holder.UserId).ShouldBeEmpty();
        api.Clock.SetTo(today.AddDays(32), 12);
        await api.RunJobsAsync();
        await api.RunJobsAsync();
        Changes(holder.UserId).ShouldBe(
            [new AffiliationChangedV1(holder.UserId, institution.Id, "expired", "manual")]);
        await api.ShouldBeAuditedBySystemAsync("access.expire-affiliation", id);
        Expiring(id).Count.ShouldBe(1);
    }

    [Fact]
    public async Task A_renewed_affiliation_is_eligible_again_and_a_date_is_announced_once()
    {
        var institution = await api.InstitutionAsync();
        using var holder = await api.ReaderAsync();
        var first = today.AddDays(10);
        var id = await api.AddAffiliationAsync(holder.UserId, institution.Id, first);
        await api.RunJobsAsync();

        await SetAffiliationEndAsync(id, today.AddDays(20));
        await api.RunJobsAsync();
        await SetAffiliationEndAsync(id, first);
        await api.RunJobsAsync();

        Expiring(id).Select(e => e.EndDate).ShouldBe([first, today.AddDays(20)]);

        api.Clock.SetTo(first.AddDays(1), 12);
        await api.RunJobsAsync();
        await SetAffiliationEndAsync(id, today.AddDays(40));
        await api.RunJobsAsync();
        api.Clock.SetTo(today.AddDays(41), 12);
        await api.RunJobsAsync();

        Expiring(id).Select(e => e.EndDate).ShouldBe([first, today.AddDays(20), today.AddDays(40)]);
        Changes(holder.UserId).Count.ShouldBe(2);
    }

    [Fact]
    public async Task A_missed_notice_is_sent_late_and_a_revoked_affiliation_gets_nothing()
    {
        var institution = await api.InstitutionAsync();
        using var holder = await api.ReaderAsync();
        var late = await api.AddAffiliationAsync(holder.UserId, institution.Id, today);
        var revoked = await api.AddAffiliationAsync(
            holder.UserId, institution.Id, today.AddDays(5), AffiliationSource.EmailDomain);
        var gone = await api.AddAffiliationAsync(
            holder.UserId, institution.Id, today.AddDays(-1), AffiliationSource.Federation);
        await api.SqlAsync($"UPDATE access.affiliation SET revoked_at = now() WHERE id IN ('{revoked}', '{gone}')");

        await api.RunJobsAsync();

        Expiring(late).Count.ShouldBe(1);
        Expiring(revoked).ShouldBeEmpty();
        Expiring(gone).ShouldBeEmpty();
        Changes(holder.UserId).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_renewal_in_progress_is_waited_for_before_the_expiry_is_read()
    {
        var institution = await api.InstitutionAsync();
        using var holder = await api.ReaderAsync();
        var id = await api.AddAffiliationAsync(holder.UserId, institution.Id, today.AddDays(-1));
        await api.ForgetRunsAsync();

        // Comme une connexion : verrou des affiliations du compte, puis nouvelle échéance, pas encore validée.
        await using var connection = new NpgsqlConnection(api.Settings["ConnectionStrings:Pnmt"] + ";Pooling=false");
        await connection.OpenAsync(Ct);
        await using var transaction = await connection.BeginTransactionAsync(Ct);
        await ExecuteAsync(
            connection,
            $"SELECT pg_advisory_xact_lock(hashtextextended('access.affiliations:{holder.UserId:N}', 0))");
        await ExecuteAsync(
            connection,
            $"UPDATE access.affiliation SET end_date = '{today.AddDays(200):yyyy-MM-dd}' WHERE id = '{id}'");

        var run = JobsApiFixture.Job(api.Worker, "affiliation-deadlines").RunDueAsync(Ct);
        await Poll.UntilNotNullAsync(async () => run.IsCompleted || await WaitingLocksAsync() > 0 ? "arrived" : null);
        await transaction.CommitAsync(Ct);

        (await run).ShouldBe(DailyJobOutcome.Completed);
        Changes(holder.UserId).ShouldBeEmpty();
    }

    // ----- Numéro d'étudiant (RG-039) -----

    [Fact]
    public async Task The_student_number_is_erased_thirty_days_after_the_decision()
    {
        const string Action = "access.erase-student-number";
        var institution = await api.InstitutionAsync();
        using var national = await api.NationalAsync();
        using var first = await api.ReaderAsync();
        using var second = await api.ReaderAsync();
        var approved = await RequestAsync(first, institution.Id);
        var pending = await RequestAsync(second, institution.Id);
        using var decision = await national.Client.PostAsJsonAsync(
            $"{Requests}/{approved}/decision", new { decision = "approve", endDate = today.AddDays(300) }, Ct);
        await ReadAsync(decision, 200);

        api.Clock.SetTo(today.AddDays(29), 12);
        await api.RunJobsAsync();
        (await NumberKeptAsync(approved)).ShouldBeTrue();

        api.Clock.SetTo(today.AddDays(30), 12);
        await api.RunJobsAsync();
        await api.RunJobsAsync();

        (await NumberKeptAsync(approved)).ShouldBeFalse();
        (await NumberKeptAsync(pending)).ShouldBeTrue();
        (await api.ScalarAsync(
            "SELECT count(*) FROM access.affiliation_request WHERE id = @id AND status = 'approved'", ("id", approved)))
            .ShouldBe(1);
        await api.ShouldBeAuditedBySystemAsync(Action, approved);
    }

    [Fact]
    public async Task Items_beyond_one_batch_are_all_processed()
    {
        const int Count = DailyJob.BatchSize * 2 + 5;
        var institution = await api.InstitutionAsync();
        using var user = await api.ReaderAsync();
        var marker = Guid.NewGuid().ToString("N");
        await api.SqlAsync(
            $"""
             INSERT INTO access.affiliation_request
                 (id, user_id, institution_id, affiliation_status, student_number, comment, status, requested_at, decided_at)
             SELECT gen_random_uuid(), '{user.UserId}', '{institution.Id}', 'student', '\x01'::bytea, '{marker}',
                    'rejected', now() - interval '60 days', now() - interval '40 days'
             FROM generate_series(1, {Count})
             """);

        await api.RunJobsAsync();

        (await api.ScalarAsync(
            "SELECT count(*) FROM access.affiliation_request WHERE comment = @marker AND student_number IS NULL",
            ("marker", marker))).ShouldBe(Count);
    }

    // ----- Planification (D10) -----

    [Fact]
    public async Task Two_workers_run_a_job_only_once()
    {
        var institution = await api.InstitutionAsync();
        using var holder = await api.ReaderAsync();
        var id = await api.AddAffiliationAsync(holder.UserId, institution.Id, today.AddDays(3));
        var second = await api.StartJobsWorkerAsync();
        try
        {
            // Le préavis que le démarrage a pu envoyer est oublié : la course porte sur ce traitement.
            await api.SqlAsync($"UPDATE access.affiliation SET expiry_notice_end_dates = '{{}}' WHERE id = '{id}'");
            var before = Expiring(id).Count;
            await api.ForgetRunsAsync();

            await using var connection = new NpgsqlConnection(api.Settings["ConnectionStrings:Pnmt"] + ";Pooling=false");
            await connection.OpenAsync(Ct);
            await using var transaction = await connection.BeginTransactionAsync(Ct);
            await ExecuteAsync(
                connection,
                $"SELECT pg_advisory_xact_lock(hashtextextended('access.affiliations:{holder.UserId:N}', 0))");

            var first = JobsApiFixture.Job(api.Worker, "affiliation-deadlines").RunDueAsync(Ct);
            await Poll.UntilNotNullAsync(async () => await WaitingLocksAsync() > 0 ? "held" : null);
            var other = await JobsApiFixture.Job(second, "affiliation-deadlines").RunDueAsync(Ct)
                .WaitAsync(TimeSpan.FromSeconds(20), Ct);
            await transaction.CommitAsync(Ct);

            other.ShouldBe(DailyJobOutcome.Busy);
            (await first).ShouldBe(DailyJobOutcome.Completed);
            (await JobsApiFixture.Job(second, "affiliation-deadlines").RunDueAsync(Ct)).ShouldBe(DailyJobOutcome.NotDue);
            (Expiring(id).Count - before).ShouldBe(1);
        }
        finally
        {
            await api.StopWorkerAsync(second);
        }
    }

    [Fact]
    public async Task A_missed_run_is_caught_up_at_startup()
    {
        var institution = await api.InstitutionAsync();
        using var provider = await ProviderAsync(institution, endDate: today.AddDays(2));
        await api.ForgetRunsAsync();
        await api.SqlAsync(
            $"INSERT INTO access.scheduled_job (name, last_run_on) VALUES ('expired-accounts', '{today:yyyy-MM-dd}')");
        api.Clock.SetTo(today.AddDays(4), 12);

        var worker = api.StartWorker("background");
        try
        {
            await Poll.UntilNotNullAsync(async () => string.Equals(await StatusAsync(provider.UserId), "disabled", StringComparison.Ordinal) ? "done" : null);
            await Poll.UntilNotNullAsync(async () => await LastRunAsync("expired-accounts") == today.AddDays(4) ? "marked" : null);
        }
        finally
        {
            await api.StopWorkerAsync(worker);
        }
    }

    [Fact]
    public async Task The_next_run_starts_at_one_in_the_morning()
    {
        var institution = await api.InstitutionAsync();
        using var provider = await ProviderAsync(institution, endDate: today.AddDays(1));
        await api.ForgetRunsAsync();
        // Avant 01:00, l'échéance due est celle de la veille, déjà faite.
        await api.SqlAsync(
            $"INSERT INTO access.scheduled_job (name, last_run_on) VALUES ('expired-accounts', '{today:yyyy-MM-dd}')");
        api.Clock.SetTo(today.AddDays(1), 0, 59, 50);

        var worker = api.StartWorker("background");
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(4), Ct);
            (await StatusAsync(provider.UserId)).ShouldBe("active");
            api.Clock.GetUtcNow().Hour.ShouldBe(0);

            await Poll.UntilNotNullAsync(async () => string.Equals(await StatusAsync(provider.UserId), "disabled", StringComparison.Ordinal) ? "done" : null);
            api.Clock.GetUtcNow().Hour.ShouldBe(1);
        }
        finally
        {
            await api.StopWorkerAsync(worker);
        }
    }

    [Theory]
    [InlineData("2026-03-10T00:59:59Z", "2026-03-09", 1)]
    [InlineData("2026-03-10T01:00:00Z", "2026-03-10", 86400)]
    [InlineData("2026-03-10T23:00:00Z", "2026-03-10", 7200)]
    public void Schedule_is_computed_in_utc(string now, string due, int seconds)
    {
        var instant = DateTimeOffset.Parse(now, System.Globalization.CultureInfo.InvariantCulture);

        DailyJob.DueDate(instant).ShouldBe(DateOnly.Parse(due, System.Globalization.CultureInfo.InvariantCulture));
        DailyJob.DelayUntilNextRun(instant).ShouldBe(TimeSpan.FromSeconds(seconds));
    }

    // ----- Partitions d'audit -----

    [Fact]
    public async Task Partitions_of_the_next_three_months_are_created()
    {
        var month = new DateOnly(2041, 5, 15);
        api.Clock.SetTo(month, 12);
        var job = JobsApiFixture.Job(api.Worker, "audit-partitions");
        await api.ForgetRunsAsync();

        (await api.RunAsync(job)).ShouldBe(DailyJobOutcome.Completed);

        foreach (var name in new[] { "audit_entry_2041_06", "audit_entry_2041_07", "audit_entry_2041_08" })
        {
            (await PartitionExistsAsync(name)).ShouldBeTrue(name);
        }

        (await PartitionExistsAsync("audit_entry_2041_05")).ShouldBeFalse();
        (await PartitionExistsAsync("audit_entry_2041_09")).ShouldBeFalse();
    }

    [Fact]
    public async Task A_month_already_in_the_default_partition_is_reported_without_blocking_the_others()
    {
        await api.SqlAsync(
            """
            INSERT INTO audit.audit_entry (id, occurred_at, actor_roles, action, correlation_id, outcome)
            VALUES (gen_random_uuid(), '2045-03-02T00:00:00Z', ARRAY[]::text[], 'test.default', 'test', 'success')
            """);
        api.Clock.SetTo(new DateOnly(2045, 1, 15), 12);
        var job = JobsApiFixture.Job(api.Worker, "audit-partitions");
        await api.ForgetRunsAsync();

        (await api.RunAsync(job)).ShouldBe(DailyJobOutcome.Failed);

        (await PartitionExistsAsync("audit_entry_2045_02")).ShouldBeTrue();
        (await PartitionExistsAsync("audit_entry_2045_03")).ShouldBeFalse();
        (await PartitionExistsAsync("audit_entry_2045_04")).ShouldBeTrue();
        (await api.ScalarAsync("SELECT count(*) FROM audit.scheduled_job")).ShouldBe(0);
    }

    // ----- Outils -----

    private static Task<HttpResponseMessage> RequestAffiliationAsync(Actor actor, Guid institutionId) =>
        actor.Client.PostAsJsonAsync(MyRequests, new { institutionId, status = "researcher" }, Ct);

    private static async Task<Guid> RequestAsync(Actor actor, Guid institutionId)
    {
        using var response = await actor.Client.PostAsJsonAsync(
            MyRequests, new { institutionId, status = "student", studentNumber = "N-0001" }, Ct);
        return (await ReadAsync(response, 201)).GetProperty("id").GetGuid();
    }

    private async Task<HttpClient> NationalClientAsync() => (await api.NationalAsync()).Client;

    private async Task<Actor> ProviderAsync(Institution institution, DateOnly endDate)
    {
        var actor = await api.ActorAsync(
            new SubjectAssignment(Role.Reader, ScopeUnitId: null),
            new SubjectAssignment(Role.DigitizationProvider, institution.Id));
        await api.SqlAsync(
            $"UPDATE access.user_profile SET provider_company = '{Company}', account_end_date = '{endDate:yyyy-MM-dd}' WHERE id = '{actor.UserId}'");
        return actor;
    }

    private async Task<Guid> AssignmentAsync(Guid userId, string role, DateOnly endDate)
    {
        await api.SqlAsync(
            $"UPDATE access.role_assignment SET end_date = '{endDate:yyyy-MM-dd}' WHERE user_id = '{userId}' AND role = '{role}'");
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AccessDbContext>();
        return db.RoleAssignments.Single(a => a.UserId == userId && a.Role == role).Id;
    }

    private async Task<bool> RevokedAsync(Guid assignmentId) => await api.ScalarAsync(
        "SELECT count(*) FROM access.role_assignment WHERE id = @id AND revoked_at IS NOT NULL",
        ("id", assignmentId)) == 1;

    private async Task<string> StatusAsync(Guid userId)
    {
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AccessDbContext>();
        return db.Users.Single(u => u.Id == userId).Status.ToString().ToLowerInvariant();
    }

    private async Task<bool> LiftableAsync(Guid userId) => await api.ScalarAsync(
        "SELECT count(*) FROM access.user_profile WHERE id = @id AND status_liftable_by_institution",
        ("id", userId)) == 1;

    private async Task<bool> NumberKeptAsync(Guid requestId) => await api.ScalarAsync(
        "SELECT count(*) FROM access.affiliation_request WHERE id = @id AND student_number IS NOT NULL",
        ("id", requestId)) == 1;

    private Task SetAffiliationEndAsync(Guid id, DateOnly endDate) => api.SqlAsync(
        $"UPDATE access.affiliation SET end_date = '{endDate:yyyy-MM-dd}' WHERE id = '{id}'");

    private IReadOnlyList<AffiliationExpiringV1> Expiring(Guid affiliationId) =>
        [.. api.Events.Of<AffiliationExpiringV1>().Where(e => e.AffiliationId == affiliationId)];

    private IReadOnlyList<AffiliationChangedV1> Changes(Guid userId) =>
        [.. api.Events.Of<AffiliationChangedV1>().Where(e => e.UserId == userId)];

    private IReadOnlyList<ProviderAccountExpiringV1> Notices(Guid userId) =>
        [.. api.Events.Of<ProviderAccountExpiringV1>().Where(e => e.UserId == userId)];

    private async Task<DateOnly?> LastRunAsync(string name)
    {
        await using var connection = new NpgsqlConnection(api.Settings["ConnectionStrings:Pnmt"]);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(
            "SELECT last_run_on FROM access.scheduled_job WHERE name = @name", connection);
        command.Parameters.AddWithValue("name", name);
        await using var reader = await command.ExecuteReaderAsync(Ct);
        return await reader.ReadAsync(Ct) ? await reader.GetFieldValueAsync<DateOnly>(0, Ct) : null;
    }

    private async Task<bool> PartitionExistsAsync(string name) => await api.ScalarAsync(
        "SELECT count(*) FROM pg_inherits WHERE inhrelid = to_regclass('audit.' || @name)", ("name", name)) == 1;

    private Task<long> WaitingLocksAsync() => api.ScalarAsync(
        "SELECT count(*) FROM pg_locks WHERE locktype = 'advisory' AND NOT granted "
        + "AND database = (SELECT oid FROM pg_database WHERE datname = current_database())");

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Ct);
    }

    // Toute écriture de ce compte échoue, jusqu'à la libération.
    private async Task<BrokenRow> BrokenRowAsync(Guid userId)
    {
        await api.SqlAsync(
            $"""
             CREATE FUNCTION public.test_broken_row() RETURNS trigger LANGUAGE plpgsql AS $$
             BEGIN
                 IF NEW.id = '{userId}' THEN RAISE EXCEPTION 'broken row'; END IF;
                 RETURN NEW;
             END $$;
             CREATE TRIGGER test_broken_row BEFORE UPDATE ON access.user_profile
                 FOR EACH ROW EXECUTE FUNCTION public.test_broken_row();
             """);
        return new BrokenRow(api);
    }

    private sealed class BrokenRow(JobsApiFixture api) : IAsyncDisposable
    {
        private bool _disposed;

        public async ValueTask DisposeAsync()
        {
            if (!_disposed)
            {
                _disposed = true;
                await api.SqlAsync(
                    "DROP TRIGGER test_broken_row ON access.user_profile; DROP FUNCTION public.test_broken_row();");
            }
        }
    }
}
