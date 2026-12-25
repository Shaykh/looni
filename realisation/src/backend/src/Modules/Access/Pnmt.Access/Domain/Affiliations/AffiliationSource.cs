namespace Pnmt.Access.Domain.Affiliations;

/// <summary>Origine enregistrée ; l'affiliation implicite d'un rôle (RG-037) n'est jamais stockée.</summary>
public enum AffiliationSource
{
    EmailDomain,
    Manual,
    Federation,
}
