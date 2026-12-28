using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Jobs;

/// <summary>Appelle une commande sur un compte et invalide ensuite le cache de son sujet (D4).</summary>
public interface IAccountCommandRunner
{
    Task<Result> RunAsync(object command, CancellationToken ct);
}
