using System.Linq.Expressions;
using Microsoft.AspNetCore.Http;
using Pnmt.Infrastructure.Common.Persistence;

namespace Pnmt.Infrastructure.Common.Security;

/// <inheritdoc cref="IScopeFilter"/>
public sealed class ScopeFilter(IHttpContextAccessor httpContextAccessor) : IScopeFilter
{
    public IQueryable<T> Apply<T>(
        IQueryable<T> query, Expression<Func<T, Guid?>> unitId, IQueryable<UnitDescendant> descendants)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(unitId);
        ArgumentNullException.ThrowIfNull(descendants);

        var scopes = EndpointScopes.Of(httpContextAccessor.HttpContext);
        if (scopes.IsGlobal)
        {
            return query;
        }

        if (scopes.UnitIds.Count == 0)
        {
            return query.Where(_ => false);
        }

        // Un seul paramètre SQL (= ANY) pour les portées ; les descendants restent dans la base.
        var ids = scopes.UnitIds.ToArray();
        Expression<Func<Guid?, bool>> inScope = unit =>
            descendants.Any(row => ids.Contains(row.AncestorId) && (Guid?)row.DescendantId == unit);
        var body = new ParameterReplacer(inScope.Parameters[0], unitId.Body).Visit(inScope.Body);

        return query.Where(Expression.Lambda<Func<T, bool>>(body, unitId.Parameters));
    }

    private sealed class ParameterReplacer(ParameterExpression parameter, Expression replacement) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) =>
            node == parameter ? replacement : node;
    }
}
