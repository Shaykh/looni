using JasperFx.CodeGeneration;
using JasperFx.CodeGeneration.Frames;
using JasperFx.CodeGeneration.Model;
using Wolverine.Runtime;

namespace Pnmt.Infrastructure.Common.Messaging;

/// <summary>
/// Abandonne la transaction et les messages si un résultat est en échec. Avec <c>guardsCommit</c>, ouvre le bloc des
/// trames de validation, fermé par <see cref="EndOfSuccessBlockFrame"/>.
/// </summary>
internal sealed class DiscardOnFailureFrame(Variable[] results, bool guardsCommit) : AsyncFrame
{
    private Variable _context = null!;

    public override void GenerateCode(GeneratedMethod method, ISourceWriter writer)
    {
        var failed = string.Join(" || ", results.Select(result => $"{result.Usage}.IsFailure"));

        writer.Write($"BLOCK:if ({failed})");
        foreach (var result in results)
        {
            writer.Write(
                $"await {typeof(ResultRollback).FullName}.{nameof(ResultRollback.DiscardAsync)}({_context.Usage}, {result.Usage}).ConfigureAwait(false);");
        }

        writer.FinishBlock();
        if (guardsCommit)
        {
            writer.Write($"BLOCK:if (!({failed}))");
        }

        Next?.GenerateCode(method, writer);
    }

    public override IEnumerable<Variable> FindVariables(IMethodVariables chain)
    {
        _context = chain.FindVariable(typeof(MessageContext));
        yield return _context;

        foreach (var result in results)
        {
            yield return result;
        }
    }
}
