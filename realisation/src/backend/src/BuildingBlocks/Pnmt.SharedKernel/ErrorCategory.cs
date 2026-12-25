namespace Pnmt.SharedKernel;

public enum ErrorCategory
{
    Validation,
    NotFound,
    Forbidden,
    Unauthorized,
    Conflict,
    Gone,
    PreconditionFailed,
    PreconditionRequired,
    PayloadTooLarge,
    UnsupportedMediaType,
    Unavailable,
}
