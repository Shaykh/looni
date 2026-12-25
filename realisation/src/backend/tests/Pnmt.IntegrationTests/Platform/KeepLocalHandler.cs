using Wolverine;

namespace Pnmt.IntegrationTests.Platform;

public static class KeepLocalHandler
{
    public static void Handle(KeepLocal message, Envelope envelope, HostProbe probe)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentNullException.ThrowIfNull(probe);

        probe.Record(message.Id, envelope.Destination!.Scheme);
    }
}
