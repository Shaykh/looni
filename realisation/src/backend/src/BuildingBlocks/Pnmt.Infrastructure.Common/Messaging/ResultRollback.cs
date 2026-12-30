using System.ComponentModel;
using Pnmt.SharedKernel;
using Wolverine.Runtime;

namespace Pnmt.Infrastructure.Common.Messaging;

/// <summary>Appelé par le code que Wolverine génère (voir <see cref="ResultRollbackPolicy"/>).</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class ResultRollback
{
    public static async Task DiscardAsync(MessageContext context, Result result)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(result);

        // Annule la transaction, s'il y en a une, et vide les messages publiés ou en cascade.
        await context.ClearAllAsync().ConfigureAwait(false);

        // La réponse demandée faisait partie des messages abandonnés. Sans effet pour un appel dans le processus,
        // qui l'a déjà reçue.
        if (!string.IsNullOrEmpty(context.Envelope?.ReplyRequested))
        {
            await context.EnqueueCascadingAsync(result).ConfigureAwait(false);
        }
    }
}
