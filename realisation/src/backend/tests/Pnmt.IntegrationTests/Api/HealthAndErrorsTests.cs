using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

namespace Pnmt.IntegrationTests.Api;

[Trait("Category", "Integration")]
public sealed class HealthAndErrorsTests(PlatformContainersFixture containers) : IClassFixture<PlatformContainersFixture>
{
    private const string FailingRoute = "/test/failure";

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Health_endpoint_returns_ok(string path)
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Unhandled_exception_returns_problem_json_without_technical_detail()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri(FailingRoute, UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var problem = JsonDocument.Parse(body);
        problem.RootElement.GetProperty("code").GetString().ShouldBe("server.error");
        problem.RootElement.GetProperty("traceId").GetString().ShouldNotBeNullOrEmpty();
        body.ShouldNotContain(FailingStartupFilter.SecretDetail);
    }

    private WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting(
                "Pnmt:StudentNumber:Keys:1", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
            foreach (var (key, value) in containers.GetSettings())
            {
                builder.UseSetting(key, value);
            }

            // Exigée au démarrage ; aucun appel au fournisseur d'identité ici.
            builder.UseSetting("Pnmt:Identity:BaseUrl", "http://identity.test.invalid");
            builder.UseSetting("Pnmt:Identity:AdminClientSecret", Guid.NewGuid().ToString("N"));

            builder.ConfigureTestServices(services => services.AddSingleton<IStartupFilter, FailingStartupFilter>());
        });

    /// <summary>Route levant une exception, enregistrée uniquement dans la factory de test.</summary>
    private sealed class FailingStartupFilter : IStartupFilter
    {
        public const string SecretDetail = "technical-detail-that-must-not-leak";

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.UseEndpoints(endpoints => endpoints
                .MapGet(FailingRoute, string () => throw new InvalidOperationException(SecretDetail))
                .AllowAnonymous());
        };
    }
}
