namespace Pnmt.Notification.Templates;

/// <summary>Objet et corps en texte brut.</summary>
public sealed record EmailContent(string Subject, string Body)
{
    // Le corps peut porter un motif : jamais dans un journal.
    public override string ToString() => nameof(EmailContent);
}
