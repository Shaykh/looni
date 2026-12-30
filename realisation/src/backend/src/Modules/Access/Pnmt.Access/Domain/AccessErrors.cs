using Pnmt.SharedKernel;

namespace Pnmt.Access.Domain;

/// <summary>Erreurs des habilitations : codes du Guide A7.</summary>
public static class AccessErrors
{
    public static Error DuplicateEmail { get; } = new(
        ErrorCodes.UserDuplicateEmail, "Courriel déjà utilisé par un compte.", ErrorCategory.Conflict);

    public static Error RoleAlreadyAssigned { get; } = new(
        ErrorCodes.UserRoleAlreadyAssigned, "Rôle déjà attribué sur cette portée.", ErrorCategory.Conflict);

    public static Error AffiliationRequestPending { get; } = new(
        ErrorCodes.AffiliationRequestPending,
        "Une demande est déjà en attente pour cet établissement.",
        ErrorCategory.Conflict);

    public static Error UserNotFound { get; } = new(
        ErrorCodes.UserNotFound, "Compte introuvable.", ErrorCategory.NotFound);

    public static Error RoleAssignmentNotFound { get; } = new(
        ErrorCodes.UserRoleAssignmentNotFound, "Affectation de rôle introuvable.", ErrorCategory.NotFound);

    /// <summary>Refus qu'aucun code plus précis ne décrit (RG-018).</summary>
    public static Error AccessDenied { get; } =
        new(ErrorCodes.AccessDenied, "Droits insuffisants.", ErrorCategory.Forbidden);

    public static Error RoleNotAssignable { get; } = new(
        ErrorCodes.UserRoleNotAssignable, "Vous ne pouvez pas gérer ce rôle.", ErrorCategory.Forbidden);

    public static Error SelfChangeForbidden { get; } = new(
        ErrorCodes.UserSelfChangeForbidden, "Action interdite sur votre propre compte.", ErrorCategory.Forbidden);

    public static Error LastNationalAdmins { get; } = new(
        ErrorCodes.UserLastNationalAdmins,
        "Il doit rester deux administrateurs nationaux actifs.",
        ErrorCategory.Conflict);

    public static Error AffiliationNotFound { get; } = new(
        ErrorCodes.AffiliationNotFound, "Affiliation introuvable.", ErrorCategory.NotFound);

    public static Error AffiliationRequestNotFound { get; } = new(
        ErrorCodes.AffiliationRequestNotFound, "Demande d'affiliation introuvable.", ErrorCategory.NotFound);

    public static Error AffiliationRequestAlreadyDecided { get; } = new(
        ErrorCodes.AffiliationRequestAlreadyDecided, "Demande d'affiliation déjà traitée.", ErrorCategory.Conflict);

    public static Error Stale { get; } = new(
        ErrorCodes.ConcurrencyStale, "La ressource a été modifiée entre-temps.", ErrorCategory.PreconditionFailed);

    public static Error Invalid(string field, string message) => new(
        ErrorCodes.ValidationFailed,
        "Données invalides.",
        ErrorCategory.Validation,
        new Dictionary<string, string[]>(StringComparer.Ordinal) { [field] = [message] });
}
