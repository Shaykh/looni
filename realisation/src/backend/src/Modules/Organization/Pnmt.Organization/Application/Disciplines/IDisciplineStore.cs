using Pnmt.Organization.Domain.Disciplines;

namespace Pnmt.Organization.Application.Disciplines;

public interface IDisciplineStore
{
    /// <summary>Discipline suivie par le contexte ; <c>null</c> si elle n'existe pas.</summary>
    Task<Discipline?> FindAsync(Guid disciplineId, CancellationToken ct = default);

    /// <summary>Référentiel trié par code puis identifiant.</summary>
    Task<IReadOnlyList<Discipline>> ListAsync(bool activeOnly, CancellationToken ct = default);

    void Add(Discipline discipline);
}
