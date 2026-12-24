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
    public const string ServerError = "server.error";
}
