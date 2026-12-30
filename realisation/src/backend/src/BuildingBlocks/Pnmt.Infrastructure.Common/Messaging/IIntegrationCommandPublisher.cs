namespace Pnmt.Infrastructure.Common.Messaging;

/// <summary>
/// Publie une commande de traitement (catalogue §6) causée par un événement : dans un handler, elle part avec
/// l'Outbox quand le handler a réussi.
/// </summary>
public interface IIntegrationCommandPublisher
{
    /// <param name="payload">Type marqué <c>[IntegrationCommand]</c>.</param>
    /// <param name="cause">Événement à l'origine : <c>causationId</c>, corrélation, acteur et portée en viennent.</param>
    Task PublishAsync<T>(T payload, IIntegrationEventEnvelope cause, CancellationToken ct = default)
        where T : notnull;
}
