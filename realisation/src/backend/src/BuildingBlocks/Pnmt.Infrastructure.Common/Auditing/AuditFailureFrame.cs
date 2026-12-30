using JasperFx.CodeGeneration;
using JasperFx.CodeGeneration.Frames;
using JasperFx.CodeGeneration.Model;
using Microsoft.Extensions.Logging;

namespace Pnmt.Infrastructure.Common.Auditing;

/// <summary>Entoure la suite de la chaîne : toute exception est tracée puis relancée telle quelle.</summary>
internal sealed class AuditFailureFrame(Variable audit) : AsyncFrame
{
    private Variable? _logger;

    public override void GenerateCode(GeneratedMethod method, ISourceWriter writer)
    {
        writer.Write("BLOCK:try");
        Next?.GenerateCode(method, writer);
        writer.FinishBlock();
        writer.Write("BLOCK:catch (System.Exception)");
        writer.Write(
            $"await {typeof(AuditMiddleware).FullName}.{nameof(AuditMiddleware.FailedAsync)}({audit.Usage}, {_logger!.Usage}).ConfigureAwait(false);");
        writer.Write("throw;");
        writer.FinishBlock();
    }

    public override IEnumerable<Variable> FindVariables(IMethodVariables chain)
    {
        _logger = chain.FindVariable(typeof(ILogger));
        yield return _logger;
        yield return audit;
    }
}
