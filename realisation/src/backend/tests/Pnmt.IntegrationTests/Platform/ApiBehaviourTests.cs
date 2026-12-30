using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

namespace Pnmt.IntegrationTests.Platform;

/// <summary>Réponses de l'API réelle : authentification, validation, unicité, CORS, journaux.</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class ApiBehaviourTests(LedgerApiFixture api) : IClassFixture<LedgerApiFixture>
{
    private const string Profile = "/api/backoffice/v1/users/me/profile";

    [Fact]
    public async Task Request_without_token_gets_401_problem_json()
    {
        using var client = api.CreateClient();

        using var response = await client.GetAsync(new Uri(Profile, UriKind.Relative), TestContext.Current.CancellationToken);

        response.Headers.WwwAuthenticate.ShouldNotBeEmpty();
        await ShouldBeProblemAsync(response, HttpStatusCode.Unauthorized, "auth.required");
    }

    [Fact]
    public async Task Token_signed_by_another_key_gets_401()
    {
        using var other = new TestTokenIssuer();
        using var client = api.CreateClient(other.Create(roles: ["national-admin"], acr: "mfa"));

        using var response = await client.GetAsync(new Uri(LedgerEndpoints.Restricted, UriKind.Relative), TestContext.Current.CancellationToken);

        await ShouldBeProblemAsync(response, HttpStatusCode.Unauthorized, "auth.required");
    }

    [Fact]
    public async Task Policy_refusal_gets_403_access_denied()
    {
        using var client = api.CreateClient(api.Tokens.Create(roles: ["reader"]));

        using var response = await client.GetAsync(new Uri(LedgerEndpoints.Restricted, UriKind.Relative), TestContext.Current.CancellationToken);

        await ShouldBeProblemAsync(response, HttpStatusCode.Forbidden, "access.denied");
    }

    [Theory]
    [InlineData("pwd", HttpStatusCode.Forbidden)]
    [InlineData("mfa", HttpStatusCode.OK)]
    public async Task Missing_second_factor_gets_403_mfa_required(string acr, HttpStatusCode expected)
    {
        using var client = api.CreateClient(api.Tokens.Create(acr: acr));

        using var response = await client.GetAsync(new Uri(LedgerEndpoints.MfaRestricted, UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(expected);
        if (expected == HttpStatusCode.Forbidden)
        {
            await ShouldBeProblemAsync(response, expected, "auth.mfa-required");
        }
    }

    [Fact]
    public async Task Invalid_command_gets_422_with_camel_case_fields_and_logs_no_value()
    {
        const string Secret = "value-that-must-not-reach-the-logs";
        var ct = TestContext.Current.CancellationToken;
        using var client = api.CreateClient(api.Tokens.Create());
        var id = Guid.CreateVersion7();
        var console = Console.Out;
        using var captured = new StringWriter();
        using var synchronized = TextWriter.Synchronized(captured);

        HttpResponseMessage response;
        Console.SetOut(synchronized);
        try
        {
            response = await client.PostAsJsonAsync(LedgerEndpoints.Entries, new RecordEntry(id, string.Empty, Secret), ct);
        }
        finally
        {
            Console.SetOut(console);
        }

        using (response)
        {
            var problem = await ShouldBeProblemAsync(response, HttpStatusCode.UnprocessableEntity, "validation.failed");
            var errors = problem.GetProperty("errors");
            errors.GetProperty("code").GetArrayLength().ShouldBe(1);
            errors.GetProperty("ownerLabel").GetArrayLength().ShouldBe(1);
        }

        captured.ToString().ShouldNotContain(Secret);
        (await CountEntriesAsync("id = @value", id)).ShouldBe(0);
    }

    [Fact]
    public async Task Duplicate_unique_value_gets_409_and_writes_nothing()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = api.CreateClient(api.Tokens.Create());
        using var first = await client.PostAsJsonAsync(LedgerEndpoints.Entries, new RecordEntry(Guid.CreateVersion7(), "unique", "a"), ct);
        first.StatusCode.ShouldBe(HttpStatusCode.Created);
        // Aucun worker dans cette classe : les événements publiés restent dans la file.
        await Poll.UntilNotNullAsync(async () => await api.QueueDepthAsync(LedgerApiFixture.Queue) == 1 ? "queued" : null);
        var second = Guid.CreateVersion7();

        using var response = await client.PostAsJsonAsync(LedgerEndpoints.Entries, new RecordEntry(second, "unique", "b"), ct);

        await ShouldBeProblemAsync(response, HttpStatusCode.Conflict, "discipline.duplicate-code");
        (await CountEntriesAsync("id = @value", second)).ShouldBe(0);
        // La transaction annulée emporte l'événement : rien de plus dans la file, rien en attente d'envoi.
        await Task.Delay(TimeSpan.FromSeconds(3), ct);
        (await api.QueueDepthAsync(LedgerApiFixture.Queue)).ShouldBe(1);
        (await ScalarAsync("SELECT count(*) FROM wolverine.wolverine_outgoing_envelopes", value: null)).ShouldBe(0);
    }

    [Fact]
    public async Task Configured_origin_is_allowed_and_sees_etag_and_location()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = api.CreateClient();
        using var preflight = new HttpRequestMessage(HttpMethod.Options, Profile);
        preflight.Headers.Add("Origin", ApiFixture.AllowedOrigin);
        preflight.Headers.Add("Access-Control-Request-Method", "PATCH");
        preflight.Headers.Add("Access-Control-Request-Headers", "authorization,if-match");

        using var allowed = await client.SendAsync(preflight, ct);

        allowed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        allowed.Headers.GetValues("Access-Control-Allow-Origin").ShouldBe([ApiFixture.AllowedOrigin]);

        using var request = new HttpRequestMessage(HttpMethod.Get, Profile);
        request.Headers.Add("Origin", ApiFixture.AllowedOrigin);
        using var response = await client.SendAsync(request, ct);
        response.Headers.GetValues("Access-Control-Expose-Headers").Single().Split(',')
            .ShouldBe(["ETag", "Location"], ignoreOrder: true);
    }

    [Fact]
    public async Task Unknown_origin_gets_no_cors_header()
    {
        using var client = api.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, Profile);
        request.Headers.Add("Origin", "https://elsewhere.test.invalid");

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.Headers.Contains("Access-Control-Allow-Origin").ShouldBeFalse();
    }

    private static async Task<JsonElement> ShouldBeProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.ShouldBe(status);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        document.RootElement.GetProperty("code").GetString().ShouldBe(code);
        document.RootElement.GetProperty("traceId").GetString().ShouldNotBeNullOrEmpty();
        return document.RootElement.Clone();
    }

    private Task<long> CountEntriesAsync(string filter, object value) =>
        ScalarAsync($"SELECT count(*) FROM {LedgerDbContext.Schema}.ledger_entry WHERE {filter}", value);

    private async Task<long> ScalarAsync(string sql, object? value)
    {
        await using var connection = new NpgsqlConnection(api.Settings["ConnectionStrings:Pnmt"]);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        if (value is not null)
        {
            command.Parameters.AddWithValue("value", value);
        }

        return (long)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }
}
