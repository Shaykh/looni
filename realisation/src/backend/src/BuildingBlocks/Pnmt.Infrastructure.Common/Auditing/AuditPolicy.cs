using System.Reflection;
using JasperFx;
using JasperFx.CodeGeneration;
using JasperFx.CodeGeneration.Frames;
using JasperFx.CodeGeneration.Model;
using Pnmt.SharedKernel;
using Wolverine.Configuration;
using Wolverine.Runtime.Handlers;

namespace Pnmt.Infrastructure.Common.Auditing;

/// <summary>
/// Ajoute <see cref="AuditMiddleware"/> aux commandes <see cref="AuditedAttribute"/>. Ordre généré : transaction
/// (ouverte par Wolverine), validation, audit, handler ; une commande refusée par la validation n'est pas tracée.
/// </summary>
internal sealed class AuditPolicy : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        foreach (var chain in chains.Where(chain => chain.MessageType.IsDefined(typeof(AuditedAttribute), inherit: false)))
        {
            var begin = Call(nameof(AuditMiddleware.Begin));
            var audit = begin.ReturnVariable!;

            chain.Middleware.Add(begin);
            chain.Middleware.Add(new AuditFailureFrame(audit));

            // Avant l'enregistrement des changements, pour que le message parte avec eux.
            var result = chain.Handlers
                .SelectMany(handler => handler.Creates)
                .FirstOrDefault(variable => typeof(Result).IsAssignableFrom(variable.VariableType));
            var complete = Call(result is null ? nameof(AuditMiddleware.CompleteAsync) : nameof(AuditMiddleware.CompleteWithResultAsync));
            if (result is not null)
            {
                complete.Arguments[0] = result;
            }

            chain.Postprocessors.Insert(0, complete);
            chain.PostCommitPostprocessors.Add(Call(nameof(AuditMiddleware.RejectedAsync)));
        }
    }

    private static MethodCall Call(string method) =>
        new(typeof(AuditMiddleware), typeof(AuditMiddleware).GetMethod(method, BindingFlags.Public | BindingFlags.Static)!);
}
