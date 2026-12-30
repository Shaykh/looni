using System.Net.Http.Json;
using System.Text.Json;
using Pnmt.Access.Contracts.IntegrationEvents;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Access;
using Pnmt.IntegrationTests.Fixtures;
using Pnmt.Notification.Contracts.Commands;
using Pnmt.Notification.Templates;
using Shouldly;

using static Pnmt.IntegrationTests.Access.AccessApiFixture;
using static Pnmt.IntegrationTests.Notification.NotificationApiFixture;

namespace Pnmt.IntegrationTests.Notification;

/// <summary>Courriels d'habilitation : gabarits, destinataires et envoi unique (RG-250 à RG-252).</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class NotificationTests(NotificationApiFixture api) : IClassFixture<NotificationApiFixture>, IAsyncLifetime
{
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    public ValueTask InitializeAsync()
    {
        api.EnsureWorker();
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task US006_Assigned_role_is_announced_to_its_holder()
    {
        var institution = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var holder = await api.ReaderAsync();
        // Sans lien avec l'établissement, le compte est invisible de son administrateur (H6).
        await api.AffiliateAsync(holder.UserId, institution.Id);
        var end = Today.AddYears(1);

        using var response = await admin.Client.PostAsJsonAsync(
            Assignments(holder.UserId), Grant(Role.Validator, institution.Ufr, end), Ct);
        await ReadAsync(response, 201);

        var mail = (await api.SettledMailsToAsync(AddressOf(holder))).ShouldHaveSingleItem();
        mail.From.ShouldBe(Sender);
        mail.Subject.ShouldBe("PNMT : un rôle vous a été attribué");
        mail.Body.ShouldContain(
            $"Le rôle « Validateur » vous a été attribué sur « UFR », jusqu'au {end:dd'/'MM'/'yyyy} inclus.");
        mail.Body.ShouldContain($"{Portal}/mon-compte\n");
        (await api.CountAsync(holder.UserId, "sent")).ShouldBe(1);
        (await api.MailsToAsync(AddressOf(admin))).ShouldBeEmpty();
    }

    [Fact]
    public async Task US007_Revoked_role_is_announced_even_with_optional_emails_disabled()
    {
        var institution = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var holder = await api.ActorAsync(
            new SubjectAssignment(Role.Reader, ScopeUnitId: null), new SubjectAssignment(Role.Validator, institution.Ufr));
        await DisableEmailsAsync(holder);
        using var national = (await api.NationalAsync()).Client;
        var (user, _) = await GetUserAsync(national, holder.UserId);
        var assignment = user.GetProperty("roleAssignments").EnumerateArray()
            .Single(item => string.Equals(item.GetProperty("role").GetString(), Role.Validator, StringComparison.Ordinal))
            .GetProperty("id").GetGuid();

        using var response = await admin.Client.DeleteAsync(
            new Uri($"{Assignments(holder.UserId)}/{assignment}", UriKind.Relative), Ct);
        response.EnsureSuccessStatusCode();

        var mail = (await api.SettledMailsToAsync(AddressOf(holder))).ShouldHaveSingleItem();
        mail.Subject.ShouldBe("PNMT : un rôle vous a été retiré");
        mail.Body.ShouldContain("Le rôle « Validateur » vous a été retiré sur « UFR ».\nMotif : retrait par un administrateur.");
        mail.Body.ShouldContain($"{Portal}/mon-compte\n");
    }

    [Fact]
    public async Task US011_Request_is_announced_to_the_usable_admins_who_accept_emails()
    {
        var institution = await api.InstitutionAsync();
        var other = await api.InstitutionAsync();
        using var first = await api.InstitutionAdminAsync(institution);
        using var second = await api.InstitutionAdminAsync(institution);
        using var muted = await api.InstitutionAdminAsync(institution);
        using var suspended = await api.InstitutionAdminAsync(institution);
        using var ended = await api.InstitutionAdminAsync(institution);
        using var expired = await api.InstitutionAdminAsync(institution);
        using var revoked = await api.InstitutionAdminAsync(institution);
        using var elsewhere = await api.InstitutionAdminAsync(other);
        using var requester = await api.ActorAsync(
            new SubjectAssignment(Role.Reader, ScopeUnitId: null),
            new SubjectAssignment(Role.InstitutionAdmin, institution.Id));
        await api.SqlAsync(
            $"UPDATE access.user_profile SET notification_prefs = jsonb_build_object('email', false, 'inApp', true) WHERE id = '{muted.UserId}'");
        await api.SqlAsync($"UPDATE access.user_profile SET status = 'suspended' WHERE id = '{suspended.UserId}'");
        await api.SqlAsync($"UPDATE access.user_profile SET account_end_date = current_date WHERE id = '{ended.UserId}'");
        await api.SqlAsync($"UPDATE access.role_assignment SET end_date = current_date - 1 WHERE user_id = '{expired.UserId}'");
        await api.SqlAsync($"UPDATE access.role_assignment SET revoked_at = now() WHERE user_id = '{revoked.UserId}'");

        await RequestAffiliationAsync(requester, institution.Id);

        foreach (var admin in new[] { first, second })
        {
            var mail = (await api.SettledMailsToAsync(AddressOf(admin))).ShouldHaveSingleItem();
            mail.Subject.ShouldBe("PNMT : une demande d'affiliation à traiter");
            mail.Body.ShouldContain("Une demande d'affiliation (statut : étudiant) à « Université ");
            mail.Body.ShouldContain($"{Backoffice}/demandes-affiliation\n");
        }

        foreach (var excluded in new[] { muted, suspended, ended, expired, revoked, elsewhere, requester })
        {
            (await api.MailsToAsync(AddressOf(excluded))).ShouldBeEmpty();
        }

        // La préférence est relue à l'envoi : l'envoi est écarté, et noté.
        (await api.CountAsync(muted.UserId, "skipped")).ShouldBe(1);
        (await api.ScalarAsync(
            "SELECT count(*) FROM notification.notification WHERE recipient_user_id = @user", ("user", requester.UserId)))
            .ShouldBe(0);
    }

    [Fact]
    public async Task US012_Rejection_carries_the_reason_and_approval_does_not()
    {
        var institution = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var refused = await api.ReaderAsync();
        using var accepted = await api.ReaderAsync();
        await DisableEmailsAsync(refused);
        var refusedRequest = await RequestAffiliationAsync(refused, institution.Id);
        var acceptedRequest = await RequestAffiliationAsync(accepted, institution.Id);

        await DecideAsync(admin, refusedRequest, new { decision = "reject", reason = "Pièce illisible <b>\"motif\"</b>." });
        await DecideAsync(
            admin, acceptedRequest, new { decision = "approve", endDate = Today.AddYears(1), reason = "Note interne" });

        var rejection = (await api.SettledMailsToAsync(AddressOf(refused))).ShouldHaveSingleItem();
        rejection.Subject.ShouldBe("PNMT : votre demande d'affiliation est refusée");
        rejection.Body.ShouldContain("a été refusée.\nMotif : Pièce illisible <b>\"motif\"</b>.");
        rejection.Body.ShouldContain($"{Portal}/mon-compte\n");
        var approval = (await api.SettledMailsToAsync(AddressOf(accepted))).ShouldHaveSingleItem();
        approval.Subject.ShouldBe("PNMT : votre demande d'affiliation est approuvée");
        approval.Body.ShouldContain("à « Université ");
        approval.Body.ShouldContain($"{Portal}/mon-compte\n");
        approval.Body.ShouldNotContain("Note interne");
        approval.Body.ShouldNotContain("Motif");
    }

    [Fact]
    public async Task US012_Expiry_notice_is_sent_to_the_holder_despite_the_preference()
    {
        var institution = await api.InstitutionAsync();
        using var holder = await api.ReaderAsync();
        await DisableEmailsAsync(holder);
        var end = Today.AddDays(30);

        await api.PublishRawAsync(EventEnvelope(
            "access.affiliation-expiring.v1",
            new AffiliationExpiringV1(Guid.NewGuid(), holder.UserId, institution.Id, end)));

        var mail = (await api.SettledMailsToAsync(AddressOf(holder))).ShouldHaveSingleItem();
        mail.Subject.ShouldBe("PNMT : votre affiliation arrive à échéance");
        mail.Body.ShouldContain($"Dernier jour de validité : {end:dd'/'MM'/'yyyy}.");
        mail.Body.ShouldContain($"{Portal}/mon-compte\n");
    }

    [Fact]
    public async Task Provider_is_told_that_the_account_expires()
    {
        using var holder = await api.ReaderAsync();
        await DisableEmailsAsync(holder);
        var end = new DateOnly(2030, 3, 1);

        await api.PublishRawAsync(EventEnvelope(
            "access.provider-account-expiring.v1", new ProviderAccountExpiringV1(holder.UserId, end)));

        var mail = (await api.SettledMailsToAsync(AddressOf(holder))).ShouldHaveSingleItem();
        mail.Subject.ShouldBe("PNMT : votre compte prestataire arrive à échéance");
        // La date de fin est le premier jour sans droits : le dernier jour d'accès est la veille.
        mail.Body.ShouldContain(
            "Votre compte prestataire prend fin le 01/03/2030 : à partir de cette date, il n'ouvre plus aucun droit. "
            + "Dernier jour de validité du compte : 28/02/2030.");
        mail.Body.ShouldContain($"{Portal}/mon-compte\n");
        (await api.ScalarAsync(
            "SELECT count(*) FROM notification.notification WHERE recipient_user_id = @user AND template_code = @code AND status = 'sent'",
            ("user", holder.UserId),
            ("code", TemplateCodes.ProviderAccountExpiring))).ShouldBe(1);
    }

    [Fact]
    public async Task Replayed_message_sends_one_email()
    {
        var institution = await api.InstitutionAsync();
        using var holder = await api.ReaderAsync();
        var envelope = EventEnvelope(
            "access.affiliation-expiring.v1",
            new AffiliationExpiringV1(Guid.NewGuid(), holder.UserId, institution.Id, Today.AddDays(30)));

        await api.PublishRawAsync(envelope);
        await api.SettledMailsToAsync(AddressOf(holder));
        await api.PublishRawAsync(envelope);
        await api.PublishRawAsync(envelope);
        await Task.Delay(TimeSpan.FromSeconds(3), Ct);
        await api.SettleAsync();

        (await api.MailsToAsync(AddressOf(holder))).ShouldHaveSingleItem();
        (await api.CountAsync(holder.UserId, "sent")).ShouldBe(1);
        // La clé d'idempotence est l'eventId de l'événement, repris en causationId de la commande.
        (await api.ScalarAsync(
            "SELECT count(*) FROM notification.notification WHERE source_event_id = @id AND template_code = @code",
            ("id", envelope.EventId),
            ("code", TemplateCodes.AffiliationExpiring))).ShouldBe(1);
    }

    [Fact]
    public async Task Failure_for_one_recipient_does_not_resend_to_the_others()
    {
        var institution = await api.InstitutionAsync();
        using var first = await api.InstitutionAdminAsync(institution);
        using var second = await api.InstitutionAdminAsync(institution);
        using var requester = await api.ReaderAsync();
        api.Failures.FailOnce(AddressOf(second));

        await RequestAffiliationAsync(requester, institution.Id);

        (await api.SettledMailsToAsync(AddressOf(second))).ShouldHaveSingleItem();
        (await api.MailsToAsync(AddressOf(first))).ShouldHaveSingleItem();
        api.Failures.Take(AddressOf(second)).ShouldBeFalse();
        (await api.CountAsync(second.UserId, "sent")).ShouldBe(1);
    }

    [Fact]
    public async Task Registration_sends_no_notification()
    {
        var subject = Guid.NewGuid().ToString();
        var email = NewEmail();
        using var client = api.SignIn(subject, email);

        using var response = await client.GetAsync(Me, Ct);
        await ReadAsync(response, 200);
        await Task.Delay(TimeSpan.FromSeconds(3), Ct);
        await api.SettleAsync();

        (await api.ScalarAsync(
            "SELECT count(*) FROM access.role_assignment a JOIN access.user_profile u ON u.id = a.user_id WHERE u.external_id = @sub",
            ("sub", subject))).ShouldBe(2);
        (await api.MailsToAsync(email)).ShouldBeEmpty();
        (await api.ScalarAsync(
            "SELECT count(*) FROM notification.notification n JOIN access.user_profile u ON u.id = n.recipient_user_id WHERE u.external_id = @sub",
            ("sub", subject))).ShouldBe(0);
    }

    [Fact]
    public async Task No_personal_data_in_events_or_logs()
    {
        const string Reason = "MotifConfidentiel-4F2A";
        var institution = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var user = await api.ReaderAsync();
        // Copie de ce qui transite : une file liée aux mêmes clés que les consommateurs.
        await using var events = await BrokerTap.OpenAsync(api, MessagingSetup.EventsExchange, "access.#");
        await using var commands = await BrokerTap.OpenAsync(api, MessagingSetup.CommandsExchange, SendNotificationV1.QueueName);

        var request = await RequestAffiliationAsync(user, institution.Id);
        await DecideAsync(admin, request, new { decision = "reject", reason = Reason });
        (await api.SettledMailsToAsync(AddressOf(user))).ShouldHaveSingleItem().Body.ShouldContain(Reason);
        await api.SettledMailsToAsync(AddressOf(admin));

        var sent = await commands.DrainAsync();
        var published = await events.DrainAsync();
        sent.Count.ShouldBe(2);
        published.ShouldNotBeEmpty();
        api.Logs.Entries.ShouldNotBeEmpty();
        var everything = published.Concat(sent).Concat(api.Logs.Entries).ToArray();
        foreach (var secret in new[] { "@seed.test.invalid", Reason, "Compte de test" })
        {
            everything.Where(text => text.Contains(secret, StringComparison.OrdinalIgnoreCase)).ShouldBeEmpty(secret);
        }

        (await api.ScalarAsync(
            """
            SELECT count(*) FROM (
                SELECT encode(body, 'escape') AS content FROM wolverine.wolverine_incoming_envelopes
                UNION ALL SELECT encode(body, 'escape') FROM wolverine.wolverine_outgoing_envelopes
                UNION ALL SELECT encode(body, 'escape') || coalesce(exception_message, '') FROM wolverine.wolverine_dead_letters
                UNION ALL SELECT n::text FROM notification.notification AS n) AS stored
            WHERE content LIKE '%@seed.test.invalid%' OR content LIKE '%MotifConfidentiel%'
            """)).ShouldBe(0);

        var causes = published.Select(body => Root(body).GetProperty("eventId").GetGuid()).ToArray();
        foreach (var command in sent)
        {
            var root = Root(command);
            root.GetProperty("eventType").GetString().ShouldBe("command");
            root.GetProperty("eventName").GetString().ShouldBe("notification.send.v1");
            root.GetProperty("eventVersion").GetInt32().ShouldBe(1);
            root.GetProperty("topic").GetString().ShouldBe("pnmt.commands");
            root.GetProperty("producer").GetString().ShouldStartWith("notification@");
            root.GetProperty("dataClassification").GetString().ShouldBe("personal");
            root.GetProperty("correlationId").GetString().ShouldNotBeNullOrEmpty();
            causes.ShouldContain(root.GetProperty("causationId").GetGuid());
            root.GetProperty("payload").EnumerateObject().Select(property => property.Name)
                .ShouldBe(["templateCode", "recipientUserId", "variables"]);
        }
    }

    private static JsonElement Root(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    private static async Task<Guid> RequestAffiliationAsync(Actor user, Guid institutionId)
    {
        using var response = await user.Client.PostAsJsonAsync(
            MyRequests, new { institutionId, status = "student" }, Ct);
        return (await ReadAsync(response, 201)).GetProperty("id").GetGuid();
    }

    private static async Task DecideAsync(Actor admin, Guid requestId, object body)
    {
        using var response = await admin.Client.PostAsJsonAsync($"{Requests}/{requestId}/decision", body, Ct);
        await ReadAsync(response, 200);
    }

    private static async Task DisableEmailsAsync(Actor reader)
    {
        using var response = await reader.Client.PatchAsJsonAsync(
            Me, new { notificationPreferences = new { email = false } }, Ct);
        await ReadAsync(response, 200);
    }
}
