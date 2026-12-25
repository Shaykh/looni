using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.IntegrationTests.Security;

/// <summary>Contrôle de portée écrit comme dans un handler de module (Guide A4).</summary>
public static class CheckScopeForTestHandler
{
    public static Task<Result> Handle(CheckScopeForTest command, IScopeGuard scope, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(scope);

        return scope.CheckAsync(command.UnitId, ct);
    }
}
