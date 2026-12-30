using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Pnmt.IntegrationTests.Fixtures;
using Pnmt.Notification.Application;
using Shouldly;
using Wolverine;

using static Pnmt.IntegrationTests.Access.AccessApiFixture;

namespace Pnmt.IntegrationTests.Notification;

/// <summary>Historique d'envoi conservé six mois (DAT §7).</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class NotificationPurgeTests(NotificationApiFixture api) : IClassFixture<NotificationApiFixture>
{
    [Fact]
    public async Task Sending_history_is_purged_after_six_months()
    {
        // Fin de mois : six mois avant le 31 août, c'est le 28 février.
        var now = new DateTimeOffset(2027, 8, 31, 1, 0, 0, TimeSpan.Zero);
        var cutoff = new DateTimeOffset(2027, 2, 28, 1, 0, 0, TimeSpan.Zero);
        var older = await AddAsync(cutoff.AddSeconds(-1), "sent");
        var skipped = await AddAsync(cutoff.AddDays(-400), "skipped");
        var failed = await AddAsync(cutoff.AddDays(-1), "failed");
        var atCutoff = await AddAsync(cutoff, "sent");
        var recent = await AddAsync(cutoff.AddSeconds(1), "sent");
        // Plus d'un lot.
        await api.SqlAsync(
            $"""
             INSERT INTO notification.notification (id, source_event_id, template_code, recipient_user_id, status, created_at)
             SELECT gen_random_uuid(), gen_random_uuid(), 'access.role-changed', gen_random_uuid(), 'sent',
                    timestamptz '{cutoff.AddDays(-10):O}'
             FROM generate_series(1, 2500)
             """);

        await PurgeAsync(now);

        (await RemainingAsync()).ShouldBe([atCutoff, recent], ignoreOrder: true);
        new[] { older, skipped, failed }.ShouldNotContain(atCutoff);

        // Rejouable sans effet.
        await PurgeAsync(now);
        (await api.ScalarAsync("SELECT count(*) FROM notification.notification")).ShouldBe(2);
    }

    [Fact]
    public async Task Purge_command_is_handled_by_the_bus()
    {
        var old = await AddAsync(DateTimeOffset.UtcNow.AddYears(-1), "sent");
        var recent = await AddAsync(DateTimeOffset.UtcNow.AddMonths(-5), "sent");
        await using var scope = api.Services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(new PurgeNotificationHistory(), Ct);

        var remaining = await RemainingAsync();
        remaining.ShouldContain(recent);
        remaining.ShouldNotContain(old);
    }

    [Fact]
    public async Task Background_worker_purges_the_history_every_day()
    {
        var old = await AddAsync(DateTimeOffset.UtcNow.AddYears(-1), "sent");
        await api.SqlAsync("DELETE FROM notification.scheduled_job");

        using var worker = api.StartDisposableWorker(new Dictionary<string, string?>(StringComparer.Ordinal));

        await Poll.UntilNotNullAsync(async () => await api.ScalarAsync(
            "SELECT count(*) FROM notification.scheduled_job WHERE name = 'notification-history-purge'") == 1 ? "done" : null);
        (await RemainingAsync()).ShouldNotContain(old);
    }

    private async Task PurgeAsync(DateTimeOffset now) => await PurgeNotificationHistoryHandler.Handle(
        new PurgeNotificationHistory(),
        api.Services.GetRequiredService<INotificationDeliveries>(),
        new FrozenClock(now),
        NullLogger<PurgeNotificationHistory>.Instance,
        Ct);

    private async Task<Guid> AddAsync(DateTimeOffset createdAt, string status)
    {
        var id = Guid.CreateVersion7();
        await api.SqlAsync(
            $"""
             INSERT INTO notification.notification (id, source_event_id, template_code, recipient_user_id, status, created_at)
             VALUES ('{id}', gen_random_uuid(), 'access.role-changed', gen_random_uuid(), '{status}', timestamptz '{createdAt:O}')
             """);
        return id;
    }

    private async Task<IReadOnlyList<Guid>> RemainingAsync()
    {
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<Pnmt.Notification.Infrastructure.NotificationDbContext>();
        return await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(
            db.Notifications.Select(record => record.Id), Ct);
    }
}
