using Pnmt.Infrastructure.Common.Messaging;
using Wolverine;

namespace Pnmt.IntegrationTests.Platform;

/// <summary>Consommateur de l'événement, découvert dans l'API comme dans les workers.</summary>
public static class EntryRecordedHandler
{
    public static void Handle(IntegrationEventEnvelope<EntryRecordedV1> message, Envelope envelope, HostProbe probe)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentNullException.ThrowIfNull(probe);

        probe.Record(message.Payload.Id, envelope.Destination!.Scheme);
    }
}
