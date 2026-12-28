namespace Pnmt.Access.Application.Users;

/// <summary>Filtres de <c>listUsers</c>. Un rôle ou un statut inconnu ne correspond à aucun compte.</summary>
public sealed record UserFilter(string? Search, string? Role, Guid? UnitId, string? Status)
{
    public override string ToString() => nameof(UserFilter);
}
