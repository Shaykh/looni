namespace Pnmt.Infrastructure.Common.Security;

/// <summary>Rôles admis par chaque politique de rôle (Sécurité §6), lus par l'autorisation et la portée.</summary>
public static class RolePolicies
{
    private static readonly string[] National = [Role.NationalAdmin];
    private static readonly string[] Administrators = [Role.NationalAdmin, Role.InstitutionAdmin];

    private static readonly Dictionary<string, IReadOnlyList<string>> ByPolicy = new(StringComparer.Ordinal)
    {
        [Policies.Pol001] = National,
        [Policies.Pol002] = Administrators,
        [Policies.Pol004] = Administrators,
        [Policies.Pol005] = Administrators,
        [Policies.Pol006] = National,
        [Policies.Pol007] = Administrators,
        [Policies.Pol008] = Administrators,
        [Policies.Pol034] = [Role.Reader],
    };

    /// <summary>Rôles admis ; vide pour une politique sans exigence de rôle.</summary>
    public static IReadOnlyList<string> For(string policy) => ByPolicy.GetValueOrDefault(policy) ?? [];
}
