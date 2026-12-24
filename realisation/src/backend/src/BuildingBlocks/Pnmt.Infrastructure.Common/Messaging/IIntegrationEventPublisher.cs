namespace Pnmt.Infrastructure.Common.Messaging;

/// <summary>Unique voie de publication des événements d'intégration (Outbox, Guide A9).</summary>
public interface IIntegrationEventPublisher
{
    Task PublishAsync<T>(T payload, Guid? scopeUnitId = null, CancellationToken ct = default)
        where T : notnull;
}
