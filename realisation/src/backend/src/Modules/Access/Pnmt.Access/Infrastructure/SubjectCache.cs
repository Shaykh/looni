using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;
using Pnmt.Access.Application.Subjects;

namespace Pnmt.Access.Infrastructure;

/// <summary>
/// Cache des droits (D4) : 10 s en mémoire, 50 s dans Valkey quand il est configuré. HybridCache borne la copie en
/// mémoire d'une valeur relue de Valkey à la durée qui reste à celle-ci : les durées ne se cumulent pas, et aucun
/// droit n'est servi plus de 60 s après son changement, même sans invalidation. L'invalidation agit en général tout de
/// suite, mais une lecture en cours à ce moment peut remettre l'ancien droit en cache : la garantie reste 60 s, car la
/// lecture est bornée (<see cref="SubjectStore.LoadTimeout"/>).
/// </summary>
public sealed partial class SubjectCache(HybridCache cache, SubjectStore store, ILogger<SubjectCache> logger)
    : ISubjectCache
{
    /// <summary>Préfixe des clés ; seule donnée variable : le <c>sub</c>.</summary>
    public const string KeyPrefix = "subject:";

    public static readonly TimeSpan LocalLifetime = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan SharedLifetime = TimeSpan.FromSeconds(50);

    private static readonly HybridCacheEntryOptions Options = new()
    {
        Expiration = SharedLifetime,
        LocalCacheExpiration = LocalLifetime,
    };

    public ValueTask<SubjectSnapshot> GetAsync(string externalId, CancellationToken ct) =>
        cache.GetOrCreateAsync(
            KeyPrefix + externalId,
            (store, externalId),
            static async (state, token) => await state.store.LoadAsync(state.externalId, token).ConfigureAwait(false),
            Options,
            cancellationToken: ct);

    public async Task InvalidateAsync(string externalId, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(externalId);

        try
        {
            // La copie en mémoire est retirée avant l'appel à Valkey, même si celui-ci échoue.
            await cache.RemoveAsync(KeyPrefix + externalId, ct).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogSharedInvalidationFailed(logger, exception);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Shared subject cache invalidation failed; the entry expires by itself")]
    private static partial void LogSharedInvalidationFailed(ILogger logger, Exception exception);
}
