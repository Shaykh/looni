namespace Pnmt.Access.Domain.Users;

/// <summary>
/// Ce que le traitement quotidien a déjà fait pour une date de fin de compte. Hors de <c>user_profile</c> : le
/// marquer ne change pas l'ETag du compte.
/// </summary>
public sealed class AccountExpiryMark(Guid userId, string kind, DateOnly endDate)
{
    public const int KindMaxLength = 20;

    /// <summary>Compte échu recopié vers le fournisseur d'identité.</summary>
    public const string IdentitySynced = "identity-sync";

    /// <summary>Préavis de fin d'un compte prestataire publié (RG-023).</summary>
    public const string ProviderNoticed = "provider-notice";

    public Guid UserId { get; private set; } = userId;

    public string Kind { get; private set; } = kind;

    public DateOnly EndDate { get; private set; } = endDate;
}
