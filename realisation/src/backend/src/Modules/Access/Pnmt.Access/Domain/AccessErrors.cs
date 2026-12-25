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
}
