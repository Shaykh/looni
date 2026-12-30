using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using RabbitMQ.Client;
using Shouldly;
using Wolverine;
using Wolverine.RabbitMQ;

namespace Pnmt.IntegrationTests.Organization;

/// <summary>API réelle ; une file que l'API n'écoute pas retient les événements du référentiel.</summary>
public sealed class OrganizationApiFixture(PlatformContainersFixture containers) : ApiFixture(containers)
{
    public const string Institutions = "/api/backoffice/v1/organizations";
    public const string PublicInstitutions = "/api/public/v1/organizations";
    public const string Disciplines = "/api/backoffice/v1/disciplines";
    public const string PublicDisciplines = "/api/public/v1/disciplines";

    private const string EventQueue = "pnmt.test.organization-events";

    private readonly List<JsonElement> _events = [];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static string UnitPath(Guid id) => $"{Institutions}/{id}";

    public static string SettingsPath(Guid id) => $"{Institutions}/{id}/settings";

    public static string Unique(string prefix) => $"{prefix} {Guid.NewGuid().ToString("N")[..12]}";

    public static string UniqueDomain() => $"d{Guid.NewGuid().ToString("N")[..12]}.example";

    /// <summary>Compte en base avec ces affectations, et son client authentifié avec second facteur.</summary>
    public async Task<Actor> ActorAsync(string acr = "mfa", params SubjectAssignment[] assignments)
    {
        var subject = Guid.NewGuid().ToString();
        var userId = await AccessSeed.AddUserAsync(Services, subject, assignments);
        return new Actor(userId, CreateClient(Tokens.Create(subject, acr: acr)));
    }

    public Task<Actor> NationalAsync() => ActorAsync("mfa", new SubjectAssignment(Role.NationalAdmin, ScopeUnitId: null));

    public Task<Actor> AdminOfAsync(Guid unitId) => ActorAsync("mfa", new SubjectAssignment(Role.InstitutionAdmin, unitId));

    /// <summary>Établissement créé par l'API.</summary>
    public static async Task<Guid> InstitutionAsync(HttpClient national, params string[] emailDomains)
    {
        ArgumentNullException.ThrowIfNull(national);

        using var response = await national.PostAsJsonAsync(
            Institutions,
            new
            {
                name = Unique("Université"),
                acronym = Unique("U"),
                type = "university",
                sector = "public",
                emailDomains,
            },
            Ct);
        return (await ShouldBeAsync(response, HttpStatusCode.Created)).GetProperty("id").GetGuid();
    }

    public static async Task<Guid> ChildAsync(HttpClient client, Guid parentId, string type, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(client);

        using var response = await client.PostAsJsonAsync(
            $"{UnitPath(parentId)}/children", new { type, name = name ?? Unique("Unité") }, Ct);
        return (await ShouldBeAsync(response, HttpStatusCode.Created)).GetProperty("id").GetGuid();
    }

    public static async Task<JsonElement> GetAsync(HttpClient client, string path)
    {
        ArgumentNullException.ThrowIfNull(client);

        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), Ct);
        return await ShouldBeAsync(response, HttpStatusCode.OK);
    }

    /// <summary>Ressource et son ETag.</summary>
    public static async Task<(JsonElement Body, string ETag)> ReadAsync(HttpClient client, string path)
    {
        ArgumentNullException.ThrowIfNull(client);

        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), Ct);
        var body = await ShouldBeAsync(response, HttpStatusCode.OK);
        return (body, response.Headers.ETag.ShouldNotBeNull().ToString());
    }

    /// <summary><c>PATCH</c> ou <c>PUT</c> avec l'ETag donné, ou sans <c>If-Match</c>.</summary>
    public static async Task<HttpResponseMessage> SendAsync(
        HttpClient client, HttpMethod method, string path, object body, string? etag)
    {
        ArgumentNullException.ThrowIfNull(client);

        using var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(body) };
        if (etag is not null)
        {
            request.Headers.TryAddWithoutValidation("If-Match", etag);
        }

        return await client.SendAsync(request, Ct);
    }

    /// <summary>Lit l'ETag courant puis modifie l'unité.</summary>
    public static async Task<HttpResponseMessage> PatchUnitAsync(HttpClient client, Guid unitId, object body)
    {
        var (_, etag) = await ReadAsync(client, UnitPath(unitId));
        return await SendAsync(client, HttpMethod.Patch, UnitPath(unitId), body, etag);
    }

    public static async Task<JsonElement> ShouldBeAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        ArgumentNullException.ThrowIfNull(response);

        var content = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.ShouldBe(status, content);
        using var document = JsonDocument.Parse(content);
        return document.RootElement.Clone();
    }

    public static async Task<JsonElement> ShouldBeProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var problem = await ShouldBeAsync(response, status);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        problem.GetProperty("code").GetString().ShouldBe(code);
        return problem;
    }

    /// <summary>Événements publiés dont le payload désigne cette unité, après au moins <paramref name="count"/>.</summary>
    public async Task<IReadOnlyList<JsonElement>> EventsOfAsync(Guid unitId, int count)
    {
        var factory = new ConnectionFactory
        {
            HostName = Settings["Pnmt:Messaging:Host"]!,
            Port = int.Parse(Settings["Pnmt:Messaging:Port"]!, System.Globalization.CultureInfo.InvariantCulture),
            UserName = Settings["Pnmt:Messaging:UserName"]!,
            Password = Settings["Pnmt:Messaging:Password"]!,
            VirtualHost = VirtualHost,
        };
        await using var connection = await factory.CreateConnectionAsync(Ct);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: Ct);

        return await Poll.UntilNotNullAsync<IReadOnlyList<JsonElement>>(async () =>
        {
            while (await channel.BasicGetAsync(EventQueue, autoAck: true, Ct) is { } message)
            {
                using var document = JsonDocument.Parse(message.Body);
                _events.Add(document.RootElement.Clone());
            }

            var found = _events.Where(e => e.GetProperty("payload").GetProperty("unitId").GetGuid() == unitId).ToList();
            return found.Count >= count ? found : null;
        });
    }

    public async Task<long> ScalarAsync(string sql, params object[] parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);

        await using var connection = new NpgsqlConnection(Settings["ConnectionStrings:Pnmt"]);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var parameter in parameters)
        {
            command.Parameters.Add(new NpgsqlParameter { Value = parameter });
        }

        return Convert.ToInt64(await command.ExecuteScalarAsync(Ct), System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Nombre d'entrées d'audit d'une action sur une ressource, avec ce résultat.</summary>
    public async Task<long> AuditCountAsync(string action, Guid resourceId, string outcome)
    {
        await Poll.UntilNotNullAsync(async () => await ScalarAsync(
            "SELECT count(*) FROM wolverine.wolverine_incoming_envelopes WHERE received_at LIKE 'local://audit%' AND status <> 'Handled'") == 0
            ? "drained"
            : null);

        return await ScalarAsync(
            "SELECT count(*) FROM audit.audit_entry WHERE action = $1 AND resource_id = $2 AND outcome = $3",
            action,
            resourceId,
            outcome);
    }

    protected override void ConfigureServices(IServiceCollection services, string host) =>
        services.ConfigureWolverine(options => options.ListenToRabbitQueue(
            EventQueue, queue => queue.BindExchange(MessagingSetup.EventsExchange, "organization.*.v1")));
}
