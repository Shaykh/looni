namespace Pnmt.Infrastructure.Common.Security;

/// <summary>Utilisateur courant, lu depuis les claims du jeton (PNMT-CI-Securite.md §8).</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    string? Subject { get; }

    string? Email { get; }

    IReadOnlyCollection<string> Roles { get; }

    bool HasMfa { get; }
}
