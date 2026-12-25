using Microsoft.Extensions.DependencyInjection;
using Pnmt.IntegrationTests.Fixtures;
using Wolverine;
using Wolverine.RabbitMQ;

namespace Pnmt.IntegrationTests.Platform;

/// <summary>
/// <see cref="LedgerApiFixture"/> augmentée des commandes refusées et de leur file, à part pour ne pas changer la
/// topologie que <see cref="HostTopologyTests"/> contrôle.
/// </summary>
public sealed class RefusalApiFixture(PlatformContainersFixture containers) : LedgerApiFixture(containers)
{
    public const string RefusalQueue = "pnmt.test.refusal";

    protected override void ConfigureServices(IServiceCollection services, string host)
    {
        base.ConfigureServices(services, host);
        services.ConfigureWolverine(options =>
        {
            options.Discovery.IncludeType(typeof(RecordThenRefuseHandler));
            options.Discovery.IncludeType(typeof(PublishThenRefuseHandler));
            options.Discovery.IncludeType(typeof(RefuseFromBrokerHandler));
            options.PublishMessage<RefuseFromBroker>().ToRabbitQueue(RefusalQueue);
            options.ListenToRabbitQueue(RefusalQueue);
        });
    }
}
