using Pnmt.SharedKernel;

namespace Pnmt.Access.Domain.Roles;

/// <summary>Affectation d'un rôle, avec sa portée (Sécurité §3.1). Jamais supprimée : elle est révoquée.</summary>
public sealed class RoleAssignment : Entity<Guid>
{
    public const int RoleMaxLength = 30;

    private RoleAssignment(Guid id)
        : base(id)
    {
    }

    public Guid UserId { get; private set; }

    /// <summary>Code technique du rôle (Sécurité §2).</summary>
    public string Role { get; private set; } = string.Empty;

    public Guid? ScopeUnitId { get; private set; }

    /// <summary>Auteur ; absent pour les rôles donnés à la première connexion.</summary>
    public Guid? GrantedBy { get; private set; }

    public DateTimeOffset GrantedAt { get; private set; }

    /// <summary>Dernier jour de validité.</summary>
    public DateOnly? EndDate { get; private set; }

    public DateTimeOffset? ConfirmedAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public static RoleAssignment Grant(
        Guid userId, string role, Guid? scopeUnitId, Guid? grantedBy, DateOnly? endDate, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(role);

        return new RoleAssignment(Guid.CreateVersion7())
        {
            UserId = userId,
            Role = role,
            ScopeUnitId = scopeUnitId,
            GrantedBy = grantedBy,
            EndDate = endDate,
            GrantedAt = now,
        };
    }

    /// <summary>Non révoquée et non échue ce jour-là.</summary>
    public bool IsActiveOn(DateOnly today) => RevokedAt is null && (EndDate is not { } end || end >= today);

    public void Revoke(DateTimeOffset now) => RevokedAt = now;

    /// <summary>Revue périodique (RG-025).</summary>
    public void Confirm(DateTimeOffset now) => ConfirmedAt = now;
}
