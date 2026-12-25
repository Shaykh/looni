using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using Pnmt.Organization.Application.Units;
using Pnmt.Organization.Domain.Units;
using Pnmt.Organization.Infrastructure;
using Wolverine;

namespace Pnmt.IntegrationTests.Security;

/// <summary>API réelle avec Valkey, horloge avançable et endpoints d'essai protégés par les vraies politiques.</summary>
public sealed class SecurityApiFixture(PlatformContainersFixture containers) : ApiFixture(containers)
{
    private const int ValkeyPort = 6379;

    private IContainer? _valkey;

    public TestClock Clock { get; } = new();

    public IContainer Valkey => _valkey ?? throw new InvalidOperationException("Valkey is not started.");

    public static async Task<IContainer> StartValkeyAsync()
    {
        var valkey = new ContainerBuilder("valkey/valkey:8.1.13")
            .WithPortBinding(ValkeyPort, assignRandomHostPort: true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilCommandIsCompleted("valkey-cli", "ping"))
            .Build();
        await valkey.StartAsync();
        return valkey;
    }

    public static string ConnectionString(IContainer valkey)
    {
        ArgumentNullException.ThrowIfNull(valkey);
        return $"{valkey.Hostname}:{valkey.GetMappedPublicPort(ValkeyPort)}";
    }

    public Task<Guid> AddUserAsync(string subject, params SubjectAssignment[] assignments) =>
        AccessSeed.AddUserAsync(Services, subject, assignments);

    /// <summary>Établissement, avec une UFR et un département dessous.</summary>
    public async Task<(Guid University, Guid Ufr, Guid Department)> AddInstitutionAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..12];
        await using var scope = Services.CreateAsyncScope();
        var tree = scope.ServiceProvider.GetRequiredService<IUnitTree>();
        var db = scope.ServiceProvider.GetRequiredService<OrganizationDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var university = (await tree.CreateInstitutionAsync(
            new NewInstitution(UnitType.University, $"Université {suffix}", $"U{suffix}", Sector.Public), ct)).Value;
        await db.SaveChangesAsync(ct);
        var ufr = (await tree.CreateChildAsync(university.Id, new NewUnit(UnitType.Ufr, "UFR"), ct)).Value;
        await db.SaveChangesAsync(ct);
        var department = (await tree.CreateChildAsync(ufr.Id, new NewUnit(UnitType.Department, "Département"), ct)).Value;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return (university.Id, ufr.Id, department.Id);
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (_valkey is not null)
        {
            await _valkey.DisposeAsync();
        }
    }

    protected override async Task<IReadOnlyDictionary<string, string?>> CreateSettingsAsync()
    {
        _valkey = await StartValkeyAsync();
        return new Dictionary<string, string?>(await base.CreateSettingsAsync(), StringComparer.Ordinal)
        {
            ["ConnectionStrings:Valkey"] = ConnectionString(_valkey),
        };
    }

    protected override void ConfigureServices(IServiceCollection services, string host)
    {
        services.AddSingleton<TimeProvider>(Clock);
        services.Configure<MemoryCacheOptions>(options => options.Clock = Clock);
        services.AddSingleton<WriteGate>();
        services.ConfigureWolverine(options =>
        {
            options.Discovery.IncludeType(typeof(CheckScopeForTestHandler));
            options.Discovery.IncludeType(typeof(RenameForTestHandler));
        });
        services.AddSingleton<IStartupFilter, SecurityEndpoints>();
    }
}
