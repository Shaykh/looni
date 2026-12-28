namespace Pnmt.Access.Contracts;

/// <summary>De quoi écrire à un compte ; à relire à chaque envoi, sans le recopier ni le journaliser.</summary>
/// <param name="EmailNotificationsEnabled">
/// Préférence des courriels facultatifs ; les notifications obligatoires l'ignorent (RG-252).
/// </param>
public sealed record AccountContact(string Email, string DisplayName, bool EmailNotificationsEnabled)
{
    // Sans les valeurs : ni adresse ni nom dans un journal par mégarde.
    public override string ToString() => nameof(AccountContact);
}
