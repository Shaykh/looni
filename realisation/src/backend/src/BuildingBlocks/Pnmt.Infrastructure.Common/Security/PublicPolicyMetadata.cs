namespace Pnmt.Infrastructure.Common.Security;

/// <summary>
/// Politique publique d'un endpoint anonyme (Sécurité §9) : accompagne <c>AllowAnonymous()</c> et porte le
/// <c>x-policy</c> du contrat.
/// </summary>
public sealed class PublicPolicyMetadata(string policy)
{
    public string Policy { get; } = policy;
}
