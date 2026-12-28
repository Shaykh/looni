using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Pnmt.IntegrationTests.Fixtures;

namespace Pnmt.IntegrationTests.Audit;

/// <summary>API réelle, avec une adresse de client : le serveur de test n'en fournit pas.</summary>
public sealed class EndpointDenialFixture(PlatformContainersFixture containers) : ApiFixture(containers)
{
    protected override void ConfigureServices(IServiceCollection services, string host) =>
        services.AddSingleton<IStartupFilter, ClientAddressFilter>();
}
