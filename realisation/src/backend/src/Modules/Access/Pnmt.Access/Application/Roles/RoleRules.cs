using Pnmt.Infrastructure.Common.Security;

namespace Pnmt.Access.Application.Roles;

/// <summary>Rôles attribuables et forme de leur portée (RG-016, RG-017, D7, Sécurité §2 et §3.1).</summary>
public static class RoleRules
{
    public static IReadOnlyList<string> All { get; } =
    [
        Role.NationalAdmin, Role.InstitutionAdmin, Role.LibraryManager, Role.Validator, Role.DigitizationProvider,
        Role.Supervisor, Role.Depositor, Role.Reader,
    ];

    private static readonly string[] ByInstitutionAdmin =
        [Role.LibraryManager, Role.Validator, Role.Supervisor, Role.Depositor];

    /// <summary>L'acteur peut attribuer, révoquer ou confirmer ce rôle.</summary>
    public static bool CanManage(bool actorIsNational, string role) =>
        actorIsNational ? All.Contains(role, StringComparer.Ordinal) : ByInstitutionAdmin.Contains(role, StringComparer.Ordinal);

    public static bool ScopeRequired(bool actorIsNational, string role) => role switch
    {
        Role.InstitutionAdmin or Role.LibraryManager or Role.Validator or Role.DigitizationProvider => true,
        Role.Supervisor or Role.Depositor => !actorIsNational,
        _ => false,
    };

    /// <summary>La portée est un établissement, pas l'une de ses unités (Sécurité §2 et §3.1).</summary>
    public static bool ScopeIsInstitution(string role) =>
        role is Role.InstitutionAdmin or Role.DigitizationProvider;
}
