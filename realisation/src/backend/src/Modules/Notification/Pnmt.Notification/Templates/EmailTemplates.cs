using System.Globalization;
using System.Text;

namespace Pnmt.Notification.Templates;

/// <summary>Courriels en français, texte brut, sans contenu de document (RG-251).</summary>
public static class EmailTemplates
{
    private const string Signature =
        "Ce message automatique est envoyé par la Plateforme Nationale des Mémoires et Thèses de Côte d'Ivoire. "
        + "Merci de ne pas y répondre.";

    public static EmailContent RoleAssigned(string role, string? unitName, DateOnly? endDate, string link)
    {
        var sentence = new StringBuilder("Le rôle « ").Append(Labels.OfRole(role)).Append(" » vous a été attribué");
        AppendUnit(sentence, unitName);
        if (endDate is { } end)
        {
            sentence.Append(", jusqu'au ").Append(Format(end)).Append(" inclus");
        }

        return Write("PNMT : un rôle vous a été attribué", sentence.Append('.').ToString(), "Consulter vos rôles", link);
    }

    /// <param name="endDate">Dernier jour du rôle échu ; absent d'un retrait décidé.</param>
    public static EmailContent RoleRevoked(
        string role, string? unitName, string reason, DateOnly? endDate, string link)
    {
        var sentence = new StringBuilder("Le rôle « ").Append(Labels.OfRole(role)).Append(" » vous a été retiré");
        AppendUnit(sentence, unitName);
        sentence.Append(".\nMotif : ").Append(Labels.OfRevocationReason(reason)).Append('.');
        if (endDate is { } end)
        {
            sentence.Append("\nDernier jour de validité : ").Append(Format(end)).Append('.');
        }

        return Write("PNMT : un rôle vous a été retiré", sentence.ToString(), "Consulter vos rôles", link);
    }

    public static EmailContent AffiliationRequested(string? institutionName, string affiliationStatus, string link) => Write(
        "PNMT : une demande d'affiliation à traiter",
        $"Une demande d'affiliation (statut : {Labels.OfAffiliationStatus(affiliationStatus)}) {To(institutionName)} "
        + "attend votre décision.",
        "Traiter la demande",
        link);

    public static EmailContent AffiliationApproved(string? institutionName, string link) => Write(
        "PNMT : votre demande d'affiliation est approuvée",
        $"Votre demande d'affiliation {To(institutionName)} a été approuvée.",
        "Consulter votre affiliation",
        link);

    public static EmailContent AffiliationRejected(string? institutionName, string? reason, string link) => Write(
        "PNMT : votre demande d'affiliation est refusée",
        $"Votre demande d'affiliation {To(institutionName)} a été refusée.\nMotif : {reason}",
        "Consulter votre demande",
        link);

    public static EmailContent AffiliationExpiring(string? institutionName, DateOnly endDate, string link) => Write(
        "PNMT : votre affiliation arrive à échéance",
        $"Votre affiliation {To(institutionName)} arrive à échéance. Dernier jour de validité : {Format(endDate)}.",
        "Consulter votre affiliation",
        link);

    /// <param name="endDate">Premier jour sans droits (RG-023), à la différence d'une affiliation.</param>
    public static EmailContent ProviderAccountExpiring(DateOnly endDate, string link) => Write(
        "PNMT : votre compte prestataire arrive à échéance",
        $"Votre compte prestataire prend fin le {Format(endDate)} : à partir de cette date, il n'ouvre plus aucun droit. "
        + $"Dernier jour de validité du compte : {Format(endDate.AddDays(-1))}.",
        "Consulter votre compte",
        link);

    private static EmailContent Write(string subject, string message, string linkLabel, string link) =>
        new(subject, $"Bonjour,\n\n{message}\n\n{linkLabel} : {link}\n\n{Signature}\n");

    private static void AppendUnit(StringBuilder sentence, string? unitName)
    {
        if (unitName is not null)
        {
            sentence.Append(" sur « ").Append(unitName).Append(" »");
        }
    }

    private static string To(string? institutionName) =>
        institutionName is null ? "à l'établissement" : $"à « {institutionName} »";

    private static string Format(DateOnly date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
}
