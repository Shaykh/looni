using JasperFx;
using JasperFx.CodeGeneration;
using JasperFx.CodeGeneration.Frames;
using JasperFx.CodeGeneration.Model;
using Microsoft.EntityFrameworkCore;
using Pnmt.SharedKernel;
using Wolverine.Attributes;
using Wolverine.Configuration;
using Wolverine.Runtime.Handlers;

namespace Pnmt.Infrastructure.Common.Messaging;

/// <summary>
/// Un <see cref="Result"/> en échec n'écrit rien et ne publie rien : la transaction de la commande est annulée,
/// écritures déjà enregistrées comprises, et les messages en attente sont abandonnés. Wolverine ne le fait de
/// lui-même que pour une exception.
/// </summary>
/// <remarks>
/// Code généré, après le handler : sur échec, <see cref="ResultRollback.DiscardAsync"/> ; l'enregistrement, la
/// validation de la transaction et l'envoi de l'Outbox ne sont exécutés que sur succès. La suite de la chaîne (audit
/// hors transaction) et la réponse ne changent pas. Sur une file, le message est acquitté sans rejeu et la réception
/// durable le marque traité.
/// </remarks>
public sealed class ResultRollbackPolicy : IHandlerPolicy
{
    public void Apply(IReadOnlyList<HandlerChain> chains, GenerationRules rules, IServiceContainer container)
    {
        ArgumentNullException.ThrowIfNull(chains);

        foreach (var chain in chains)
        {
            var results = chain.Handlers
                .SelectMany(handler => handler.Creates)
                .Where(variable => typeof(Result).IsAssignableFrom(variable.VariableType))
                .ToArray();
            if (results.Length == 0)
            {
                continue;
            }

            // Wolverine réunit tous les handlers d'un message : l'appelant ne recevrait que la première réponse, et
            // l'audit ne lirait que le premier résultat.
            if (results.Length > 1)
            {
                throw new InvalidOperationException(
                    $"Command '{chain.MessageType.FullName}' produces {results.Length} results: "
                    + "a command has exactly one handler returning one Result.");
            }

            // [Transactional] est appliqué après les politiques : l'enregistrement échapperait à la condition.
            if (UsesTransactionalAttribute(chain))
            {
                throw new InvalidOperationException(
                    $"Command '{chain.MessageType.FullName}' returns a Result: its transaction is applied "
                    + "automatically, [Transactional] is not supported.");
            }

            var save = chain.Postprocessors.OfType<MethodCall>().FirstOrDefault(IsSaveChanges);
            if (save is null)
            {
                chain.Postprocessors.Add(new DiscardOnFailureFrame(results, guardsCommit: false));
                continue;
            }

            chain.Postprocessors.Insert(chain.Postprocessors.IndexOf(save), new DiscardOnFailureFrame(results, guardsCommit: true));
            chain.Postprocessors.Add(new EndOfSuccessBlockFrame());
        }
    }

    private static bool IsSaveChanges(MethodCall call) =>
        typeof(DbContext).IsAssignableFrom(call.HandlerType)
        && string.Equals(call.Method.Name, nameof(DbContext.SaveChangesAsync), StringComparison.Ordinal);

    private static bool UsesTransactionalAttribute(HandlerChain chain) =>
        chain.MessageType.IsDefined(typeof(TransactionalAttribute), inherit: true)
        || chain.Handlers.Any(handler =>
            handler.HandlerType.IsDefined(typeof(TransactionalAttribute), inherit: true)
            || handler.Method.IsDefined(typeof(TransactionalAttribute), inherit: true));
}
