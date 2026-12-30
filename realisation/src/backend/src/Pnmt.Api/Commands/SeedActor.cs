using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Api.Commands;

/// <summary>
/// Opérateur de <c>--seed-demo</c> : les droits d'un <c>national-admin</c>, sans profil. Inscrit dans ce seul
/// processus, qui ne sert aucune requête ; les commandes gardent ainsi leurs contrôles et leur audit.
/// </summary>
public sealed class SeedActor : ICurrentUser, IScopeGuard
{
    public bool IsAuthenticated => true;

    public string? Subject => null;

    public string? Email => null;

    public IReadOnlyCollection<string> Roles => UsableRoles;

    public bool HasMfa => true;

    public Guid? UserId => null;

    public IReadOnlyCollection<string> UsableRoles { get; } = [Role.NationalAdmin];

    public IReadOnlyCollection<SubjectAffiliation> Affiliations => [];

    public Task<Result> CheckAsync(Guid unitId, CancellationToken ct = default) => Task.FromResult(Result.Success());
}
