using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using Pnmt.Infrastructure.Common.Messaging;

namespace Pnmt.Infrastructure.Common.Scheduling;

/// <summary>
/// Tâche quotidienne (D10) : exécutée à 01:00 heure d'Abidjan (UTC) et au démarrage si la dernière échéance n'a pas
/// été faite. Un verrou consultatif PostgreSQL exclut deux exécutions simultanées. Un échec est journalisé puis
/// réessayé, sans marquer le jour comme fait et sans arrêter l'hôte.
/// </summary>
public abstract partial class DailyJob(
    IConfiguration configuration,
    IHostApplicationLifetime lifetime,
    TimeProvider clock,
    ILogger logger) : BackgroundService
{
    /// <summary>Heure d'exécution ; Abidjan est en UTC.</summary>
    public static readonly TimeSpan RunAt = TimeSpan.FromHours(1);

    /// <summary>Attente tant qu'une autre instance exécute la tâche, et première reprise après un échec.</summary>
    public static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(15);

    // Chaque reprise d'un élément en échec ajoute une entrée d'audit ineffaçable : elles s'espacent.
    private static readonly TimeSpan[] FailureDelays = [RetryDelay, TimeSpan.FromHours(1), TimeSpan.FromHours(4)];

    public const int BatchSize = 100;

    /// <summary>Schéma du module, qui porte la table <c>scheduled_job</c> ; constante du code, jamais une saisie.</summary>
    public abstract string Schema { get; }

    public abstract string Name { get; }

    /// <summary>Exécute la tâche si la dernière échéance n'est pas faite et qu'aucune autre instance ne l'exécute.</summary>
    public async Task<DailyJobOutcome> RunDueAsync(CancellationToken ct)
    {
        var due = DueDate(clock.GetUtcNow());
        var connection = new NpgsqlConnection(configuration.GetConnectionString(MessagingSetup.DatabaseConnectionName));
        await using (connection.ConfigureAwait(false))
        {
            await connection.OpenAsync(ct).ConfigureAwait(false);
            if (!await LockAsync(connection, "pg_try_advisory_lock", ct).ConfigureAwait(false))
            {
                return DailyJobOutcome.Busy;
            }

            try
            {
                if (await LastRunOnAsync(connection, ct).ConfigureAwait(false) >= due)
                {
                    return DailyJobOutcome.NotDue;
                }

                var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
                if (await RunAsync(today, ct).ConfigureAwait(false) > 0)
                {
                    return DailyJobOutcome.Failed;
                }

                await MarkAsync(connection, due, ct).ConfigureAwait(false);
                return DailyJobOutcome.Completed;
            }
            finally
            {
                await LockAsync(connection, "pg_advisory_unlock", CancellationToken.None).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Jour de la dernière échéance passée : celui d'hier avant 01:00.</summary>
    public static DateOnly DueDate(DateTimeOffset now) => DateOnly.FromDateTime((now.UtcDateTime - RunAt));

    /// <summary>Attente jusqu'à la prochaine échéance.</summary>
    public static TimeSpan DelayUntilNextRun(DateTimeOffset now)
    {
        var next = DueDate(now).AddDays(1).ToDateTime(TimeOnly.FromTimeSpan(RunAt), DateTimeKind.Utc);
        return next - now.UtcDateTime;
    }

    /// <returns>Nombre d'éléments en échec.</returns>
    protected abstract Task<int> RunAsync(DateOnly today, CancellationToken ct);

    /// <summary>
    /// Traite les éléments par lots, dans l'ordre de leurs identifiants. Un élément en échec n'arrête pas les
    /// autres et n'est pas repris dans la même exécution.
    /// </summary>
    /// <param name="nextBatch">Éléments d'identifiant supérieur au curseur, triés, au plus <see cref="BatchSize"/>.</param>
    /// <param name="process">Traite un élément dans sa propre transaction ; faux ou exception : échec.</param>
    /// <returns>Nombre d'éléments en échec.</returns>
    protected async Task<int> ForEachAsync(
        Func<Guid, CancellationToken, Task<IReadOnlyList<DailyJobItem>>> nextBatch,
        Func<DailyJobItem, CancellationToken, Task<bool>> process,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(nextBatch);
        ArgumentNullException.ThrowIfNull(process);

        var failures = 0;
        var after = Guid.Empty;
        while (true)
        {
            var batch = await nextBatch(after, ct).ConfigureAwait(false);
            foreach (var item in batch)
            {
                after = item.Id;
                try
                {
                    if (!await process(item, ct).ConfigureAwait(false))
                    {
                        failures++;
                        LogItemRefused(logger, Name, item.Id);
                    }
                }
                catch (Exception exception) when (!ct.IsCancellationRequested)
                {
                    // Le type seul : un message d'erreur pourrait reprendre une valeur.
                    failures++;
                    LogItemFailed(logger, Name, item.Id, exception.GetType().Name);
                }
            }

            if (batch.Count < BatchSize)
            {
                return failures;
            }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Le bus n'est utilisable qu'une fois l'hôte démarré.
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = lifetime.ApplicationStarted.Register(() => started.TrySetResult());
        await started.Task.WaitAsync(stoppingToken).ConfigureAwait(false);

        var failures = 0;
        var failedDue = default(DateOnly);
        while (!stoppingToken.IsCancellationRequested)
        {
            var due = DueDate(clock.GetUtcNow());
            var outcome = DailyJobOutcome.Failed;
            try
            {
                outcome = await RunDueAsync(stoppingToken).ConfigureAwait(false);
                if (outcome == DailyJobOutcome.Failed)
                {
                    LogRunFailed(logger, null, Name);
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                LogRunFailed(logger, exception, Name);
            }

            if (due != failedDue || outcome is DailyJobOutcome.Completed or DailyJobOutcome.NotDue)
            {
                failures = 0;
                failedDue = due;
            }

            var delay = outcome switch
            {
                DailyJobOutcome.Failed => FailureDelays[Math.Min(failures++, FailureDelays.Length - 1)],
                DailyJobOutcome.Busy => RetryDelay,
                _ => Timeout.InfiniteTimeSpan,
            };

            // Aucune attente ne dépasse l'échéance suivante ; une exécution à cheval sur 01:00 la laisse à faire.
            var now = clock.GetUtcNow();
            var untilNext = DueDate(now) > due ? TimeSpan.Zero : DelayUntilNextRun(now);
            if (delay == Timeout.InfiniteTimeSpan || delay > untilNext)
            {
                delay = untilNext;
            }

            await Task.Delay(delay, clock, stoppingToken).ConfigureAwait(false);
        }
    }

    private async Task<bool> LockAsync(NpgsqlConnection connection, string function, CancellationToken ct)
    {
        var command = new NpgsqlCommand($"SELECT {function}(hashtextextended(@key, 0))", connection);
        await using (command.ConfigureAwait(false))
        {
            command.Parameters.AddWithValue("key", $"{Schema}.scheduled_job:{Name}");
            return (bool)(await command.ExecuteScalarAsync(ct).ConfigureAwait(false))!;
        }
    }

    private async Task<DateOnly?> LastRunOnAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        var command = new NpgsqlCommand($"SELECT last_run_on FROM {Schema}.scheduled_job WHERE name = @name", connection);
        await using (command.ConfigureAwait(false))
        {
            command.Parameters.AddWithValue("name", Name);
            var reader = await command.ExecuteReaderAsync(ct).ConfigureAwait(false);
            await using (reader.ConfigureAwait(false))
            {
                return await reader.ReadAsync(ct).ConfigureAwait(false)
                    ? await reader.GetFieldValueAsync<DateOnly>(0, ct).ConfigureAwait(false)
                    : null;
            }
        }
    }

    private async Task MarkAsync(NpgsqlConnection connection, DateOnly due, CancellationToken ct)
    {
        var command = new NpgsqlCommand(
            $"INSERT INTO {Schema}.scheduled_job (name, last_run_on) VALUES (@name, @due) "
            + "ON CONFLICT (name) DO UPDATE SET last_run_on = EXCLUDED.last_run_on",
            connection);
        await using (command.ConfigureAwait(false))
        {
            command.Parameters.AddWithValue("name", Name);
            command.Parameters.AddWithValue("due", due);
            await command.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Daily job {Job} failed; it will be retried")]
    private static partial void LogRunFailed(ILogger logger, Exception? exception, string job);

    [LoggerMessage(Level = LogLevel.Error, Message = "Daily job {Job}: item {ItemId} failed ({ErrorType})")]
    private static partial void LogItemFailed(ILogger logger, string job, Guid itemId, string errorType);

    [LoggerMessage(Level = LogLevel.Error, Message = "Daily job {Job}: item {ItemId} was refused")]
    private static partial void LogItemRefused(ILogger logger, string job, Guid itemId);
}
