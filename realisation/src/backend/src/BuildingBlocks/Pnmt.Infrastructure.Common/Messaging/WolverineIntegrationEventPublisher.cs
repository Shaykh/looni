using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel.Messaging;
using Wolverine;

namespace Pnmt.Infrastructure.Common.Messaging;

/// <summary>
/// Construit l'enveloppe et la confie au bus Wolverine courant : dans un handler transactionnel,
/// le message est enregistré dans l'Outbox avec la transaction EF Core.
/// </summary>
public sealed class WolverineIntegrationEventPublisher(IMessageBus bus, ICurrentUser currentUser, TimeProvider clock)
    : IIntegrationEventPublisher
{
    private const string EventType = "event";

    public async Task PublishAsync<T>(T payload, Guid? scopeUnitId = null, CancellationToken ct = default)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(payload);
        ct.ThrowIfCancellationRequested();

        var payloadType = typeof(T);
        var attribute = payloadType.GetCustomAttribute<IntegrationEventAttribute>()
            ?? throw new InvalidOperationException(
                $"Type '{payloadType.FullName}' is not marked with [IntegrationEvent] and cannot be published.");

        var envelope = new IntegrationEventEnvelope<T>
        {
            EventId = Guid.CreateVersion7(),
            EventType = EventType,
            EventName = attribute.Name,
            EventVersion = ParseVersion(attribute.Name),
            Topic = MessagingSetup.EventsExchange,
            Producer = GetProducer(payloadType.Assembly),
            OccurredAt = clock.GetUtcNow(),
            CorrelationId = Activity.Current?.Id ?? Guid.CreateVersion7().ToString(),
            CausationId = (bus as IMessageContext)?.Envelope?.Message is IIntegrationEventEnvelope cause ? cause.EventId : null,
            ActorUserId = Guid.TryParse(currentUser.Subject, out var actor) ? actor : null,
            ScopeUnitId = scopeUnitId,
            DataClassification = attribute.Classification,
            Payload = payload,
        };

        await bus.PublishAsync(envelope).ConfigureAwait(false);
    }

    private static int ParseVersion(string eventName)
    {
        var suffix = eventName.LastIndexOf(".v", StringComparison.Ordinal);
        return suffix >= 0
            && int.TryParse(eventName.AsSpan(suffix + 2), NumberStyles.None, CultureInfo.InvariantCulture, out var version)
            ? version
            : throw new InvalidOperationException($"Event name '{eventName}' does not end with '.vN'.");
    }

    // Pnmt.<Module>.Contracts -> <module>@<version>
    private static string GetProducer(Assembly assembly)
    {
        var segments = assembly.GetName().Name!.Split('.');
        var module = segments.Length > 1 ? segments[1] : segments[0];
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
            ?? assembly.GetName().Version!.ToString(3);

        return $"{module.ToLowerInvariant()}@{version}";
    }
}
