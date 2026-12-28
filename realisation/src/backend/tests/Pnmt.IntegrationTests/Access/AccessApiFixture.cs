using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pnmt.Access.Domain.Affiliations;
using Pnmt.Access.Infrastructure;
using Pnmt.Infrastructure.Common.Identity;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using Pnmt.Organization.Application.Units;
using Pnmt.Organization.Domain.Units;
using Pnmt.Organization.Infrastructure;
using Shouldly;

namespace Pnmt.IntegrationTests.Access;

/// <summary>API réelle ; le fournisseur d'identité est en mémoire.</summary>
public sealed class AccessApiFixture(PlatformContainersFixture containers) : ApiFixture(containers)
{
    public const string Users = "/api/backoffice/v1/users";
    public const string Me = "/api/public/v1/me";
    public const string MyRequests = "/api/public/v1/me/affiliation-requests";
    public const string Requests = "/api/backoffice/v1/affiliation-requests";
    public const string Confirmations = "/api/backoffice/v1/role-assignments/confirmations";

    public FakeIdentityProvider Identity { get; } = new();

    /// <summary>Fournisseur d'identité vu par les workers : ce qu'ils recopient s'y lit séparément.</summary>
    public FakeIdentityProvider WorkerIdentity { get; } = new();

    public RecordedEvents Events { get; } = new();

    public static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static string NewEmail() => $"compte-{Guid.NewGuid():N}@demo.example";

    public static string Assignments(Guid userId) => $"{Users}/{userId}/role-assignments";

    public async Task<Actor> ActorAsync(params SubjectAssignment[] assignments)
    {
        var subject = Guid.NewGuid().ToString();
        var userId = await AccessSeed.AddUserAsync(Services, subject, assignments);
        return new Actor(userId, subject, CreateClient(Tokens.Create(subject, acr: "mfa")));
    }

    public Task<Actor> ReaderAsync() => ActorAsync(new SubjectAssignment(Role.Reader, ScopeUnitId: null));

    /// <param name="connected">
    /// Faux : compte jamais connecté avec son second facteur, que RG-027 ne compte pas. Il le devient dès son premier
    /// appel.
    /// </param>
    public async Task<Actor> NationalAsync(bool connected = true)
    {
        var actor = await ActorAsync(new SubjectAssignment(Role.NationalAdmin, ScopeUnitId: null));
        if (connected)
        {
            await SqlAsync($"UPDATE access.user_profile SET last_login_at = now(), mfa_login_at = now() WHERE id = '{actor.UserId}'");
        }

        return actor;
    }

    public Task<Actor> InstitutionAdminAsync(Institution institution)
    {
        ArgumentNullException.ThrowIfNull(institution);
        return ActorAsync(new SubjectAssignment(Role.InstitutionAdmin, institution.Id));
    }

    /// <summary>Nouvelle authentification d'un compte : profil créé à la première requête.</summary>
    public HttpClient SignIn(
        string subject, string email, DateTimeOffset? authenticatedAt = null, bool emailVerified = true) =>
        CreateClient(Tokens.Create(
            subject, email: email, emailVerified: emailVerified, authenticatedAt: authenticatedAt ?? DateTimeOffset.UtcNow));

    /// <summary>Déclare un domaine de courriel à l'établissement, comme le ferait son paramétrage.</summary>
    public async Task<string> DeclareDomainAsync(Guid institutionId)
    {
        var domain = $"d{Guid.NewGuid().ToString("N")[..12]}.example";
        await SqlAsync(
            $"""
             INSERT INTO organization.institution_settings (institution_id, validation_levels, default_access_policy, additional_required_fields, created_at, updated_at)
             VALUES ('{institutionId}', '[]', jsonb_build_object(), ARRAY[]::text[], now(), now()) ON CONFLICT (institution_id) DO NOTHING;
             INSERT INTO organization.institution_email_domain (domain, institution_id) VALUES ('{domain}', '{institutionId}');
             """);
        return domain;
    }

    public async Task<Institution> InstitutionAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..12];
        await using var scope = Services.CreateAsyncScope();
        var tree = scope.ServiceProvider.GetRequiredService<IUnitTree>();
        var db = scope.ServiceProvider.GetRequiredService<OrganizationDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(Ct);

        var university = (await tree.CreateInstitutionAsync(
            new NewInstitution(UnitType.University, $"Université {suffix}", $"U{suffix}", Sector.Public), Ct)).Value;
        await db.SaveChangesAsync(Ct);
        var ufr = (await tree.CreateChildAsync(university.Id, new NewUnit(UnitType.Ufr, "UFR"), Ct)).Value;
        await db.SaveChangesAsync(Ct);
        var department = (await tree.CreateChildAsync(ufr.Id, new NewUnit(UnitType.Department, "Département"), Ct)).Value;
        await db.SaveChangesAsync(Ct);
        await transaction.CommitAsync(Ct);
        return new Institution(university.Id, ufr.Id, department.Id);
    }

    public async Task AffiliateAsync(Guid userId, Guid institutionId)
    {
        await using var scope = Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AccessDbContext>();
        db.Affiliations.Add(Affiliation.Create(
            userId,
            institutionId,
            AffiliationStatus.Student,
            AffiliationSource.Manual,
            DateOnly.FromDateTime(DateTime.UtcNow),
            endDate: null));
        await db.SaveChangesAsync(Ct);
    }

    public static object Grant(string role, Guid? scopeUnitId = null, DateOnly? endDate = null) =>
        new { role, scopeUnitId, endDate };

    public static object NewUser(string email, params object[] roleAssignments) =>
        new { email, displayName = "Compte Fictif", roleAssignments };

    /// <summary>Contrôle le statut et le code d'erreur d'une réponse.</summary>
    public static async Task<JsonElement> ReadAsync(HttpResponseMessage response, int status, string? code = null)
    {
        ArgumentNullException.ThrowIfNull(response);
        var text = await response.Content.ReadAsStringAsync(Ct);
        ((int)response.StatusCode).ShouldBe(status, text);
        var body = text.Length == 0 ? default : JsonSerializer.Deserialize<JsonElement>(text);
        if (code is not null)
        {
            body.GetProperty("code").GetString().ShouldBe(code, text);
        }

        return body;
    }

    public static async Task<(JsonElement User, string ETag)> GetUserAsync(HttpClient client, Guid userId)
    {
        using var response = await client.GetAsync($"{Users}/{userId}", Ct);
        var user = await ReadAsync(response, 200);
        return (user, response.Headers.ETag!.ToString());
    }

    public static async Task<HttpResponseMessage> PatchAsync(HttpClient client, Guid userId, object body, string? ifMatch)
    {
        using var request = new HttpRequestMessage(HttpMethod.Patch, $"{Users}/{userId}")
        {
            Content = JsonContent.Create(body),
        };
        if (ifMatch is not null)
        {
            request.Headers.IfMatch.Add(EntityTagHeaderValue.Parse(ifMatch));
        }

        return await client.SendAsync(request, Ct);
    }

    public static async Task<HttpResponseMessage> UpdateAsync(HttpClient client, Guid userId, object body)
    {
        var (_, etag) = await GetUserAsync(client, userId);
        return await PatchAsync(client, userId, body, etag);
    }

    public async Task<long> ScalarAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(Settings["ConnectionStrings:Pnmt"]);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }

        return Convert.ToInt64(await command.ExecuteScalarAsync(Ct), System.Globalization.CultureInfo.InvariantCulture);
    }

    public async Task SqlAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(Settings["ConnectionStrings:Pnmt"]);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Ct);
    }

    /// <summary>Attend <paramref name="count"/> entrées d'audit de cette action et de cette issue pour l'acteur.</summary>
    public Task ShouldBeAuditedAsync(string action, string outcome, Guid actorId, int count = 1) =>
        Poll.UntilNotNullAsync(async () => await ScalarAsync(
            "SELECT count(*) FROM audit.audit_entry WHERE action = @action AND outcome = @outcome AND actor_user_id = @actor",
            ("action", action),
            ("outcome", outcome),
            ("actor", actorId)) == count ? "done" : null);

    protected override void ConfigureServices(IServiceCollection services, string host)
    {
        services.AddSingleton<IIdentityProvider>(string.Equals(host, "api", StringComparison.Ordinal) ? Identity : WorkerIdentity);
        services.AddSingleton(Events);
        services.AddScoped<IIntegrationEventPublisher, RecordingPublisher>();
    }
}
