using System.Linq.Expressions;
using Pnmt.Infrastructure.Common.Persistence;

namespace Pnmt.Infrastructure.Common.Security;

/// <summary>Filtrage de portée des listes de gestion, traduit en SQL (DAT §12).</summary>
public interface IScopeFilter
{
    /// <summary>
    /// Restreint <paramref name="query"/> aux lignes dont l'unité est couverte par les portées de la requête
    /// courante ; aucune portée, aucun résultat.
    /// </summary>
    /// <param name="query">Requête du module.</param>
    /// <param name="unitId">Unité d'une ligne ; une valeur nulle n'est visible que d'une portée globale.</param>
    /// <param name="descendants">
    /// <c>db.Set&lt;UnitDescendant&gt;()</c> du même <c>DbContext</c> que <paramref name="query"/>.
    /// </param>
    IQueryable<T> Apply<T>(
        IQueryable<T> query, Expression<Func<T, Guid?>> unitId, IQueryable<UnitDescendant> descendants);
}
