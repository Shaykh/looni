using Pnmt.SharedKernel;

namespace Pnmt.Organization.Domain;

/// <summary>Erreurs du référentiel : codes du Guide A7 ; libellés affichés par le front d'après le code.</summary>
public static class OrganizationErrors
{
    public static Error UnitNotFound { get; } =
        new(ErrorCodes.OrganizationNotFound, "Unité introuvable.", ErrorCategory.NotFound);

    public static Error DisciplineNotFound { get; } =
        new(ErrorCodes.DisciplineNotFound, "Discipline introuvable.", ErrorCategory.NotFound);

    public static Error InvalidParentType { get; } = new(
        ErrorCodes.OrganizationInvalidParentType, "Type d'unité incompatible avec le parent.", ErrorCategory.Validation);

    public static Error InvalidMove { get; } =
        new(ErrorCodes.OrganizationInvalidMove, "Déplacement impossible.", ErrorCategory.Validation);

    public static Error HasActiveChildren { get; } = new(
        ErrorCodes.OrganizationHasActiveChildren, "Des sous-unités sont encore actives.", ErrorCategory.Conflict);

    /// <summary>Refus de rôle que seul le handler peut prononcer (établissement racine : POL-001).</summary>
    public static Error AccessDenied { get; } =
        new(ErrorCodes.AccessDenied, "Droits insuffisants.", ErrorCategory.Forbidden);

    public static Error Stale { get; } = new(
        ErrorCodes.ConcurrencyStale, "La ressource a été modifiée entre-temps.", ErrorCategory.PreconditionFailed);

    public static Error Duplicate { get; } = new(
        ErrorCodes.OrganizationDuplicate, "Nom ou sigle déjà utilisé par une unité active.", ErrorCategory.Conflict);

    public static Error EmailDomainTaken { get; } = new(
        ErrorCodes.OrganizationEmailDomainTaken,
        "Domaine de courriel déjà déclaré par un autre établissement.",
        ErrorCategory.Conflict);

    public static Error DuplicateDisciplineCode { get; } =
        new(ErrorCodes.DisciplineDuplicateCode, "Code de discipline déjà utilisé.", ErrorCategory.Conflict);

    public static Error DownloadLessRestrictive { get; } = new(
        ErrorCodes.RightsDownloadLessRestrictive,
        "Le téléchargement doit être au moins aussi restrictif que la consultation.",
        ErrorCategory.Validation);

    /// <param name="errors">Messages par champ, en camelCase comme au contrat.</param>
    public static Error Invalid(IReadOnlyDictionary<string, string[]> errors) =>
        new(ErrorCodes.ValidationFailed, "Données invalides.", ErrorCategory.Validation, errors);

    public static Error Invalid(string field, string message) =>
        Invalid(new Dictionary<string, string[]>(StringComparer.Ordinal) { [field] = [message] });
}
