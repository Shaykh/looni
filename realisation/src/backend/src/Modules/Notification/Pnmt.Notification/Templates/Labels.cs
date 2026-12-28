using Pnmt.Infrastructure.Common.Security;

namespace Pnmt.Notification.Templates;

/// <summary>Libellés français des codes ; un code sans libellé est repris tel quel.</summary>
internal static class Labels
{
    public static string OfRole(string code) => code switch
    {
        Role.NationalAdmin => "Administrateur national",
        Role.InstitutionAdmin => "Administrateur d'établissement",
        Role.LibraryManager => "Responsable de bibliothèque",
        Role.Validator => "Validateur",
        Role.DigitizationProvider => "Prestataire de numérisation",
        Role.Supervisor => "Encadrant",
        Role.Depositor => "Déposant",
        Role.Reader => "Lecteur",
        _ => code,
    };

    public static string OfRevocationReason(string code) => code switch
    {
        "manual" => "retrait par un administrateur",
        "expired" => "échéance atteinte",
        "periodic_review" => "revue périodique des habilitations",
        "account_disabled" => "compte désactivé",
        _ => code,
    };

    public static string OfAffiliationStatus(string code) => code switch
    {
        "student" => "étudiant",
        "researcher" => "chercheur",
        "staff" => "personnel",
        "alumni" => "ancien étudiant",
        _ => code,
    };
}
