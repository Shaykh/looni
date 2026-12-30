namespace Pnmt.Access.Contracts;

/// <summary>Demande d'affiliation décidée.</summary>
/// <param name="Reason">Motif, classé <c>restricted</c> : ni message, ni journal, ni recopie.</param>
public sealed record AffiliationDecision(string? Reason)
{
    public override string ToString() => nameof(AffiliationDecision);
}
