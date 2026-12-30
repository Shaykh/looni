using Pnmt.SharedKernel;

namespace Pnmt.Infrastructure.Common.Security;

public static class ScopeErrors
{
    public static Error OutOfScope { get; } = new(
        ErrorCodes.AccessOutOfScope, "Ressource hors de votre portée.", ErrorCategory.Forbidden);
}
