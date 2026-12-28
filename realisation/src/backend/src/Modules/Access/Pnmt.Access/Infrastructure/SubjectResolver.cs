using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Pnmt.Access.Application.Affiliations;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;
using Wolverine;

namespace Pnmt.Access.Infrastructure;

/// <inheritdoc cref="ISubjectResolver"/>
public sealed class SubjectResolver(
    SubjectCache cache,
    SubjectStore store,
    IServiceScopeFactory scopes,
    IHttpContextAccessor httpContext,
    TimeProvider clock) : ISubjectResolver
{
    public async Task<Subject?> ResolveAsync(ClaimsPrincipal principal, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(principal);

        if (principal.FindFirst("sub")?.Value is not { Length: > 0 } externalId)
        {
            return null;
        }

        var snapshot = await cache.GetAsync(externalId, ct).ConfigureAwait(false);

        // Sans courriel, c'est un compte de service ; sans courriel vérifié (RG-015), l'adresse serait réservée au
        // détriment de son titulaire. Dans les deux cas, aucun profil n'est créé ni affiliation accordée.
        var email = principal.FindFirst("email")?.Value;
        if (!string.Equals(principal.FindFirst("email_verified")?.Value, "true", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(email))
        {
            email = null;
        }

        if (email is not null && snapshot.UserId is null)
        {
            var name = principal.FindFirst("name")?.Value;
            if (await store
                .EnsureProfileAsync(externalId, email, string.IsNullOrWhiteSpace(name) ? email : name, ct)
                .ConfigureAwait(false))
            {
                snapshot = await ReloadAsync(externalId, ct).ConfigureAwait(false);
            }
        }

        // RG-027 : indépendant d'auth_time, qu'une élévation ne change pas. Cette date ne change aucun droit : le cache
        // n'est ni invalidé ni relu. Tant qu'il n'a pas expiré, l'écriture est refaite, sans effet.
        if (snapshot is { UserId: { } holder, SecondFactorSeen: false } && ClaimsCurrentUser.HasSecondFactor(principal))
        {
            await store.RecordSecondFactorAsync(holder, ct).ConfigureAwait(false);
        }

        // À chaque nouvelle authentification seulement (date de connexion, RG-027 ; affiliation, RG-035) : une
        // requête ordinaire ne coûte rien.
        if (snapshot.UserId is { } userId
            && AuthenticationTime(principal) is { } authenticatedAt
            && (snapshot.LastAuthentication is not { } last || authenticatedAt > last))
        {
            await RecordAuthenticationAsync(userId, email, authenticatedAt, ct).ConfigureAwait(false);
            snapshot = await ReloadAsync(externalId, ct).ConfigureAwait(false);
        }

        return snapshot.Evaluate(clock.GetUtcNow());
    }

    // Lecture directe après une écriture : la valeur du cache, ou une lecture encore en cours, est périmée.
    private async Task<SubjectSnapshot> ReloadAsync(string externalId, CancellationToken ct)
    {
        await cache.InvalidateAsync(externalId, ct).ConfigureAwait(false);
        return await store.LoadAsync(externalId, ct).ConfigureAwait(false);
    }

    private async Task RecordAuthenticationAsync(Guid userId, string? email, DateTimeOffset authenticatedAt, CancellationToken ct)
    {
        var entry = SubjectStore.Entry("access.automatic-affiliation", userId, clock.GetUtcNow(), httpContext.HttpContext);
        var scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            var result = await scope.ServiceProvider.GetRequiredService<IMessageBus>()
                .InvokeAsync<Result>(new ApplyAutomaticAffiliationCommand(userId, email, authenticatedAt, entry), ct)
                .ConfigureAwait(false);
            if (result.IsFailure)
            {
                throw new InvalidOperationException($"Recording the authentication failed ({result.Error.Code}).");
            }
        }
    }

    private static DateTimeOffset? AuthenticationTime(ClaimsPrincipal principal) =>
        long.TryParse(principal.FindFirst("auth_time")?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            && seconds <= DateTimeOffset.MaxValue.ToUnixTimeSeconds()
            ? DateTimeOffset.FromUnixTimeSeconds(seconds)
            : null;
}
