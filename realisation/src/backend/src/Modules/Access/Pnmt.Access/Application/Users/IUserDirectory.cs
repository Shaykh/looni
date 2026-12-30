namespace Pnmt.Access.Application.Users;

/// <summary>
/// Comptes tels que l'acteur peut les voir (H2, H6) : hors <c>national-admin</c>, seuls ceux qui ont une affectation
/// ou une affiliation active dans sa portée, et seulement ces affectations et affiliations.
/// </summary>
public interface IUserDirectory
{
    Task<bool> IsVisibleAsync(Guid userId, CancellationToken ct);

    Task<UserDto?> FindAsync(Guid userId, CancellationToken ct);

    Task<UserPage> ListAsync(UserFilter filter, int page, int pageSize, CancellationToken ct);
}
