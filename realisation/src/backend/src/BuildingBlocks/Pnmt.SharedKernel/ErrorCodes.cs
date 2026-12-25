namespace Pnmt.SharedKernel;

/// <summary>Codes d'erreur stables : exactement le tableau du Guide de conception A7.</summary>
public static class ErrorCodes
{
    public const string RequestInvalid = "request.invalid";
    public const string ValidationFailed = "validation.failed";
    public const string AuthRequired = "auth.required";
    public const string AuthMfaRequired = "auth.mfa-required";
    public const string AccessDenied = "access.denied";
    public const string AccessOutOfScope = "access.out-of-scope";
    public const string AccessLoginRequired = "access.login-required";
    public const string AccessInstitutionOnly = "access.institution-only";
    public const string AccessGuestsOnly = "access.guests-only";
    public const string DocumentNotFound = "document.not-found";
    public const string DocumentEmbargoed = "document.embargoed";
    public const string DocumentWithdrawn = "document.withdrawn";
    public const string DocumentIncomplete = "document.incomplete";
    public const string DocumentInvalidTransition = "document.invalid-transition";
    public const string DocumentSelfValidationForbidden = "document.self-validation-forbidden";
    public const string DocumentMainFileNotReady = "document.main-file-not-ready";
    public const string DocumentInvalidSpecificMetadata = "document.invalid-specific-metadata";
    public const string RightsAuthorizationRequired = "rights.authorization-required";
    public const string RightsDownloadLessRestrictive = "rights.download-less-restrictive";
    public const string FileTooLarge = "file.too-large";
    public const string FileUnsupportedType = "file.unsupported-type";
    public const string FileChecksumMismatch = "file.checksum-mismatch";
    public const string ConcurrencyPreconditionRequired = "concurrency.precondition-required";
    public const string ConcurrencyStale = "concurrency.stale";
    public const string OrganizationInvalidParentType = "organization.invalid-parent-type";
    public const string UserRoleNotAssignable = "user.role-not-assignable";
    public const string BatchNotAssigned = "batch.not-assigned";
    public const string BatchClosed = "batch.closed";
    public const string UserSelfChangeForbidden = "user.self-change-forbidden";
    public const string OrganizationNotFound = "organization.not-found";
    public const string DisciplineNotFound = "discipline.not-found";
    public const string UserNotFound = "user.not-found";
    public const string UserRoleAssignmentNotFound = "user.role-assignment-not-found";
    public const string AffiliationNotFound = "affiliation.not-found";
    public const string AffiliationRequestNotFound = "affiliation.request-not-found";
    public const string OrganizationDuplicate = "organization.duplicate";
    public const string OrganizationHasActiveChildren = "organization.has-active-children";
    public const string OrganizationEmailDomainTaken = "organization.email-domain-taken";
    public const string DisciplineDuplicateCode = "discipline.duplicate-code";
    public const string UserDuplicateEmail = "user.duplicate-email";
    public const string UserLastNationalAdmins = "user.last-national-admins";
    public const string UserRoleAlreadyAssigned = "user.role-already-assigned";
    public const string AffiliationRequestPending = "affiliation.request-pending";
    public const string AffiliationRequestAlreadyDecided = "affiliation.request-already-decided";
    public const string OrganizationInvalidMove = "organization.invalid-move";
    public const string IdentityUnavailable = "identity.unavailable";
    public const string ServerError = "server.error";
}
