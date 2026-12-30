using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Pnmt.Access.Application.Subjects;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Infrastructure;
using Pnmt.Access.Infrastructure.Keycloak;
using Pnmt.Infrastructure.Common.Identity;
using Pnmt.SharedKernel;
using Shouldly;
using Wolverine;

namespace Pnmt.Access.UnitTests;

/// <summary>Reprises vers Keycloak : la suppression d'un compte seulement (REV-01-032).</summary>
public sealed class KeycloakRetryTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Failed_creation_deletes_the_account_even_after_a_first_refusal()
    {
        using var keycloak = new StubKeycloak();
        await using var services = Services(keycloak);
        var identity = services.GetRequiredService<IIdentityProvider>();
        var bus = Substitute.For<IMessageBus>();
        bus.InvokeAsync<Result<CreatedAccount>>(Arg.Any<object>(), Arg.Any<CancellationToken>(), Arg.Any<TimeSpan?>())
            .Returns(async call =>
            {
                // La commande crée le compte, puis échoue.
                var command = (IProvisioningCommand)call.Arg<object>();
                await command.Provisioning.CreateAsync(identity, new NewIdentity("compte@demo.example", "Compte"), Ct);
                return (Result<CreatedAccount>)new Error("user.duplicate-email", "x", ErrorCategory.Conflict);
            });
        var logger = new RecordingLogger();
        var runner = new AccessCommandRunner(
            bus, Substitute.For<ISubjectCache>(), identity, services.GetRequiredService<IServiceScopeFactory>(), logger);

        await runner.CreateAsync(new BootstrapNationalAdminCommand("compte@demo.example"), Ct);

        keycloak.Calls("DELETE /admin/realms/pnmt/users/abc").ShouldBe(2);
        keycloak.Calls("POST /admin/realms/pnmt/users").ShouldBe(1);
        logger.Levels.ShouldNotContain(LogLevel.Critical);
    }

    [Fact]
    public async Task Creation_and_role_removal_are_not_retried()
    {
        using var keycloak = new StubKeycloak { RefuseCreation = true };
        await using var services = Services(keycloak);
        var identity = services.GetRequiredService<IIdentityProvider>();

        (await identity.CreateUserAsync(new NewIdentity("compte@demo.example", "Compte"), Ct)).IsFailure.ShouldBeTrue();
        (await identity.SetRolesAsync("abc", [], Ct)).IsFailure.ShouldBeTrue();

        keycloak.Calls("POST /admin/realms/pnmt/users").ShouldBe(1);
        keycloak.Calls("DELETE /admin/realms/pnmt/users/abc/role-mappings/clients/api").ShouldBe(1);
    }

    private static ServiceProvider Services(StubKeycloak keycloak)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["Pnmt:Identity:BaseUrl"] = "http://identity.test.invalid",
            ["Pnmt:Identity:AdminClientSecret"] = Guid.NewGuid().ToString("N"),
            ["Pnmt:Identity:ApiClientUuid"] = "api",
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAccessModule(configuration);
        services.AddHttpClient(KeycloakIdentityProvider.ClientName).ConfigurePrimaryHttpMessageHandler(() => keycloak);
        return services.BuildServiceProvider();
    }

    private sealed class StubKeycloak : HttpMessageHandler
    {
        private readonly ConcurrentQueue<string> _calls = new();

        public bool RefuseCreation { get; init; }

        public int Calls(string call) => _calls.Count(made => string.Equals(made, call, StringComparison.Ordinal));

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            var call = $"{request.Method} {path}";
            _calls.Enqueue(call);
            var response = call switch
            {
                _ when path.EndsWith("/token", StringComparison.Ordinal) =>
                    Json("""{"access_token":"jeton-fictif","expires_in":300}"""),
                "POST /admin/realms/pnmt/users" when !RefuseCreation => new HttpResponseMessage(HttpStatusCode.Created)
                {
                    Headers = { Location = new Uri("http://identity.test.invalid/admin/realms/pnmt/users/abc") },
                },
                "DELETE /admin/realms/pnmt/users/abc" when Calls(call) > 1 => new HttpResponseMessage(HttpStatusCode.NoContent),
                "GET /admin/realms/pnmt/users/abc/role-mappings/clients/api" => Json("""[{"name":"validator"}]"""),
                _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
            };
            return Task.FromResult(response);
        }

        private static HttpResponseMessage Json(string body) =>
            new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }

    private sealed class RecordingLogger : ILogger<AccessCommandRunner>
    {
        public ConcurrentQueue<LogLevel> Levels { get; } = new();

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Levels.Enqueue(logLevel);
    }
}
