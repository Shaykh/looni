namespace Pnmt.Infrastructure.Common.Messaging;

/// <summary>Vue non générique de l'enveloppe d'une commande, utilisée pour le routage.</summary>
public interface IIntegrationCommandEnvelope
{
    /// <summary>File de destination ; hors du JSON.</summary>
    string Queue { get; }
}
