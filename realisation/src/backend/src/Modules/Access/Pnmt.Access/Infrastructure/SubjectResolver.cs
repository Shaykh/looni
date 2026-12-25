using System.Security.Claims;
using Pnmt.Infrastructure.Common.Security;

namespace Pnmt.Access.Infrastructure;

/// <inheritdoc cref="ISubjectResolver"/>
public sealed class SubjectResolver(SubjectCache cache, SubjectStore store, TimeProvider clock) : ISubjectResolver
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
        // détriment de son titulaire. Dans les deux cas : ni profil ni rôle.
        var email = principal.FindFirst("email")?.Value;
        var verified = string.Equals(principal.FindFirst("email_verified")?.Value, "true", StringComparison.OrdinalIgnoreCase);
        if (snapshot.UserId is null && verified && !string.IsNullOrWhiteSpace(email))
        {
            var name = principal.FindFirst("name")?.Value;
            if (await store
                .EnsureProfileAsync(externalId, email, string.IsNullOrWhiteSpace(name) ? email : name, ct)
                .ConfigureAwait(false))
            {
                // Lecture directe : la valeur « sans profil » du cache, ou une lecture encore en cours, est périmée.
                await cache.InvalidateAsync(externalId, ct).ConfigureAwait(false);
                snapshot = await store.LoadAsync(externalId, ct).ConfigureAwait(false);
            }
        }

        return snapshot.Evaluate(clock.GetUtcNow());
    }
}
