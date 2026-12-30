using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Pnmt.Access.Domain.Affiliations;
using Pnmt.Access.Infrastructure;
using Pnmt.Infrastructure.Common.Scheduling;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

namespace Pnmt.IntegrationTests.Access;

/// <summary>API et worker <c>background</c> réels, sur une horloge de test ; fournisseur d'identité en mémoire.</summary>
public sealed class JobsApiFixture(PlatformContainersFixture containers) : AccessApiFixture(containers)
{
    private const int JobCount = 4;

    public TestClock Clock { get; } = new();

    /// <summary>Worker dont les tests exécutent les traitements.</summary>
    public IServiceProvider Worker { get; private set; } = null!;

    /// <summary>Jour réel à midi : loin de l'échéance de 01:00, et base de chaque test.</summary>
    public DateOnly ResetClock()
    {
        var day = DateOnly.FromDateTime(DateTime.UtcNow);
        Clock.SetTo(day, 12);
        return day;
    }

    public override async ValueTask InitializeAsync()
    {
        ResetClock();
        await base.InitializeAsync();
        Worker = await StartJobsWorkerAsync();
    }

    /// <summary>Démarre un worker et attend la fin de l'exécution qu'il lance à son démarrage.</summary>
    public async Task<IServiceProvider> StartJobsWorkerAsync()
    {
        await ForgetRunsAsync();
        var worker = StartWorker("background");
        await Poll.UntilNotNullAsync(async () => await MarkedJobsAsync() == JobCount ? "run" : null);
        return worker;
    }

    // Les connexions inutilisées de la base de cette classe ne doivent pas peser sur les classes suivantes.
    public override async ValueTask DisposeAsync()
    {
        var connectionString = Settings["ConnectionStrings:Pnmt"];
        await base.DisposeAsync();
        await using var connection = new NpgsqlConnection(connectionString);
        NpgsqlConnection.ClearPool(connection);
        GC.SuppressFinalize(this);
    }

    public static IReadOnlyList<DailyJob> Jobs(IServiceProvider worker) =>
        [.. worker.GetServices<IHostedService>().OfType<DailyJob>()];

    public static DailyJob Job(IServiceProvider worker, string name) => Jobs(worker).Single(job => string.Equals(job.Name, name, StringComparison.Ordinal));

    public Task<long> MarkedJobsAsync() => ScalarAsync(
        "SELECT (SELECT count(*) FROM access.scheduled_job) + (SELECT count(*) FROM audit.scheduled_job)");

    public Task ForgetRunsAsync() => SqlAsync("DELETE FROM access.scheduled_job; DELETE FROM audit.scheduled_job;");

    /// <summary>Exécute tous les traitements au jour de l'horloge, comme à une nouvelle échéance.</summary>
    public async Task RunJobsAsync()
    {
        await ForgetRunsAsync();
        // Les seuls traitements dont les marques sont oubliées ci-dessus ; un autre module teste les siens.
        foreach (var job in Jobs(Worker).Where(job => job.Schema is "access" or "audit"))
        {
            (await RunAsync(job)).ShouldBe(DailyJobOutcome.Completed, job.Name);
        }
    }

    /// <summary>
    /// Exécute un traitement à échéance non faite, en attendant qu'un autre worker de la classe ait fini le sien.
    /// </summary>
    public async Task<DailyJobOutcome> RunAsync(DailyJob job)
    {
        ArgumentNullException.ThrowIfNull(job);
        var outcome = DailyJobOutcome.Busy;
        await Poll.UntilNotNullAsync(async () =>
        {
            outcome = await job.RunDueAsync(Ct);
            if (outcome is not (DailyJobOutcome.Busy or DailyJobOutcome.NotDue))
            {
                return "run";
            }

            await ForgetRunsAsync();
            return null;
        });
        return outcome;
    }

    public async Task<Guid> AddAffiliationAsync(
        Guid userId, Guid institutionId, DateOnly endDate, AffiliationSource source = AffiliationSource.Manual)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AccessDbContext>();
        var affiliation = Affiliation.Create(
            userId, institutionId, AffiliationStatus.Student, source, Clock.Today.AddDays(-100), endDate);
        db.Affiliations.Add(affiliation);
        await db.SaveChangesAsync(Ct);
        return affiliation.Id;
    }

    public Task SetAccountEndDateAsync(Guid userId, DateOnly endDate) => SqlAsync(
        $"UPDATE access.user_profile SET account_end_date = '{endDate:yyyy-MM-dd}' WHERE id = '{userId}'");

    /// <summary>Entrée d'audit d'un traitement : acteur système.</summary>
    public Task ShouldBeAuditedBySystemAsync(string action, Guid resourceId, int count = 1) =>
        Poll.UntilNotNullAsync(async () => await SystemEntriesAsync(action, resourceId) == count ? "done" : null);

    public Task<long> SystemEntriesAsync(string action, Guid resourceId) => ScalarAsync(
        "SELECT count(*) FROM audit.audit_entry WHERE action = @action AND resource_id = @id "
        + "AND actor_user_id IS NULL AND outcome = 'success'",
        ("action", action),
        ("id", resourceId));

    protected override void ConfigureServices(IServiceCollection services, string host)
    {
        base.ConfigureServices(services, host);
        services.AddSingleton<TimeProvider>(Clock);
    }
}
