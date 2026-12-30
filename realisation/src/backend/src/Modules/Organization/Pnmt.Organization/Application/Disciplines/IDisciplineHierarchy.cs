using Pnmt.Organization.Domain.Disciplines;

namespace Pnmt.Organization.Application.Disciplines;

/// <summary>Lecture du parent d'une discipline, protégée contre les rattachements concurrents (pas de cycle).</summary>
public interface IDisciplineHierarchy
{
    /// <summary>
    /// Verrouille le référentiel jusqu'à la fin de la transaction, puis renvoie le parent et ses ancêtres ;
    /// <c>null</c> si la discipline n'existe pas.
    /// </summary>
    Task<DisciplineParent?> LockAndFindParentAsync(Guid parentId, CancellationToken ct = default);
}
