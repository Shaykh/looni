using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pnmt.Access.Domain;
using Pnmt.Infrastructure.Common.Identity;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;
using Polly;

namespace Pnmt.Access.Infrastructure.Keycloak;

/// <summary>
/// API d'administration de Keycloak, avec le compte de service <c>pnmt-api-admin</c>. Aucune adresse, aucun nom,
/// jeton ou secret dans les journaux ni dans les URL.
/// </summary>
public sealed partial class KeycloakIdentityProvider(
    IHttpClientFactory clients,
    IOptions<KeycloakOptions> options,
    TimeProvider clock,
    ILogger<KeycloakIdentityProvider> logger) : IIdentityProvider, IDisposable
{
    public const string ClientName = "keycloak-admin";

    /// <summary>Écriture idempotente, que la politique de reprise peut rejouer.</summary>
    public static readonly HttpRequestOptionsKey<bool> Idempotent = new("pnmt.idempotent");

    private static readonly TimeSpan TokenMargin = TimeSpan.FromSeconds(30);

    private static readonly Error Unavailable = new(
        ErrorCodes.IdentityUnavailable, "Fournisseur d'identité indisponible.", ErrorCategory.Unavailable);

    private readonly SemaphoreSlim _tokenGate = new(1, 1);
    private CachedToken? _token;

    private KeycloakOptions Settings => options.Value;

    private string Users => $"admin/realms/{Uri.EscapeDataString(Settings.Realm)}/users";

    public async Task<Result<string>> CreateUserAsync(NewIdentity identity, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(identity);

        var (firstName, lastName) = SplitName(identity.DisplayName);
        var body = new JsonObject
        {
            ["username"] = identity.Email,
            ["email"] = identity.Email,
            ["enabled"] = false,
            ["emailVerified"] = false,
            ["firstName"] = firstName,
            ["lastName"] = lastName,
        };

        string? id = null;
        var result = await RunAsync("create-account", async () =>
        {
            using var response = await SendAsync(HttpMethod.Post, Users, JsonContent.Create(body), ct).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.Created && response.Headers.Location is { } location)
            {
                id = location.ToString().TrimEnd('/').Split('/')[^1];
                return Result.Success();
            }

            if (response.StatusCode == HttpStatusCode.Conflict)
            {
                return AccessErrors.DuplicateEmail;
            }

            return response.StatusCode == HttpStatusCode.BadRequest
                && await InvalidFieldAsync(response, ct).ConfigureAwait(false) is { } field
                ? AccessErrors.Invalid(field, "Valeur refusée par le fournisseur d'identité.")
                : Refused("create-account", response);
        }, ct).ConfigureAwait(false);

        return result.IsSuccess ? id! : result.Error;
    }

    public Task<Result> DeleteUserAsync(string externalId, CancellationToken ct = default) =>
        RunAsync("delete-account", async () =>
        {
            using var response = await SendAsync(
                HttpMethod.Delete, User(externalId), content: null, ct, idempotent: true).ConfigureAwait(false);
            return response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.NotFound
                ? Result.Success()
                : Refused("delete-account", response);
        }, ct);

    public Task<Result> SetEnabledAsync(string externalId, bool enabled, CancellationToken ct = default) =>
        RunAsync("set-enabled", async () =>
        {
            using var read = await SendAsync(HttpMethod.Get, User(externalId), content: null, ct).ConfigureAwait(false);
            if (!read.IsSuccessStatusCode)
            {
                return Refused("set-enabled", read);
            }

            // Représentation complète renvoyée : une mise à jour partielle effacerait des attributs.
            var user = (await read.Content.ReadFromJsonAsync<JsonObject>(ct).ConfigureAwait(false))!;
            if (user["enabled"]?.GetValue<bool>() == enabled)
            {
                return Result.Success();
            }

            user["enabled"] = enabled;
            using var written = await SendAsync(HttpMethod.Put, User(externalId), JsonContent.Create(user), ct)
                .ConfigureAwait(false);
            return written.IsSuccessStatusCode ? Result.Success() : Refused("set-enabled", written);
        }, ct);

    public Task<Result> SetRolesAsync(
        string externalId, IReadOnlyCollection<string> roles, CancellationToken ct = default) =>
        RunAsync("set-roles", async () =>
        {
            ArgumentNullException.ThrowIfNull(roles);
            var mappings = $"{User(externalId)}/role-mappings/clients/{Uri.EscapeDataString(Settings.ApiClientUuid)}";

            var (current, readError) = await ReadRolesAsync(mappings, ct).ConfigureAwait(false);
            if (readError is not null)
            {
                return readError;
            }

            var surplus = current.Where(role => !roles.Contains(role.Key, StringComparer.Ordinal))
                .Select(role => role.Value).ToArray();
            if (surplus.Length > 0)
            {
                using var removed = await SendAsync(HttpMethod.Delete, mappings, JsonContent.Create(surplus), ct)
                    .ConfigureAwait(false);
                if (!removed.IsSuccessStatusCode)
                {
                    return Refused("set-roles", removed);
                }
            }

            var missing = roles.Where(role => !current.ContainsKey(role)).ToArray();
            if (missing.Length == 0)
            {
                return Result.Success();
            }

            var (available, availableError) = await ReadRolesAsync(mappings + "/available", ct).ConfigureAwait(false);
            if (availableError is not null)
            {
                return availableError;
            }

            // reader et depositor peuvent être hérités du rôle par défaut du realm, donc non proposés.
            if (missing.Any(role => !available.ContainsKey(role) && role is not (Role.Reader or Role.Depositor)))
            {
                LogMissingRole(logger);
                return Unavailable;
            }

            var added = missing.Where(available.ContainsKey).Select(role => available[role]).ToArray();
            if (added.Length == 0)
            {
                return Result.Success();
            }

            using var response = await SendAsync(HttpMethod.Post, mappings, JsonContent.Create(added), ct)
                .ConfigureAwait(false);
            return response.IsSuccessStatusCode ? Result.Success() : Refused("set-roles", response);
        }, ct);

    public Task<Result> SendActionsEmailAsync(
        string externalId, IReadOnlyCollection<IdentityAction> actions, CancellationToken ct = default) =>
        RunAsync("actions-email", async () =>
        {
            ArgumentNullException.ThrowIfNull(actions);
            var names = actions.Select(action => action switch
            {
                IdentityAction.VerifyEmail => "VERIFY_EMAIL",
                IdentityAction.UpdatePassword => "UPDATE_PASSWORD",
                IdentityAction.ConfigureTotp => "CONFIGURE_TOTP",
                _ => throw new ArgumentOutOfRangeException(nameof(actions)),
            }).ToArray();

            using var response = await SendAsync(
                HttpMethod.Put, User(externalId) + "/execute-actions-email", JsonContent.Create(names), ct)
                .ConfigureAwait(false);
            return response.IsSuccessStatusCode ? Result.Success() : Refused("actions-email", response);
        }, ct);

    public Task<Result> EndSessionsAsync(string externalId, CancellationToken ct = default) =>
        RunAsync("end-sessions", async () =>
        {
            using var response = await SendAsync(HttpMethod.Post, User(externalId) + "/logout", content: null, ct)
                .ConfigureAwait(false);
            return response.IsSuccessStatusCode ? Result.Success() : Refused("end-sessions", response);
        }, ct);

    public void Dispose() => _tokenGate.Dispose();

    // Keycloak exige prénom et nom : le premier mot, puis le reste. Un seul mot : le titulaire complétera.
    private static (string First, string? Last) SplitName(string displayName)
    {
        var parts = displayName.Trim().Split(' ', 2, StringSplitOptions.TrimEntries);
        return (parts[0], parts.Length > 1 ? parts[1] : null);
    }

    private static async Task<string?> InvalidFieldAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct).ConfigureAwait(false);
        var error = body.TryGetProperty("errors", out var errors) && errors.GetArrayLength() > 0 ? errors[0] : body;
        return error.TryGetProperty("field", out var field)
            ? field.GetString() switch
            {
                "firstName" or "lastName" => "displayName",
                "email" or "username" => "email",
                _ => null,
            }
            : null;
    }

    private async Task<(Dictionary<string, JsonElement> Roles, Error? Error)> ReadRolesAsync(
        string path, CancellationToken ct)
    {
        using var response = await SendAsync(HttpMethod.Get, path, content: null, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            return (new Dictionary<string, JsonElement>(StringComparer.Ordinal), Refused("set-roles", response).Error);
        }

        var roles = await response.Content.ReadFromJsonAsync<JsonElement[]>(ct).ConfigureAwait(false);
        return (roles!.ToDictionary(role => role.GetProperty("name").GetString()!, StringComparer.Ordinal), null);
    }

    private string User(string externalId) => $"{Users}/{Uri.EscapeDataString(externalId)}";

    private Result Refused(string operation, HttpResponseMessage response)
    {
        LogRefused(logger, operation, (int)response.StatusCode);
        return Unavailable;
    }

    private async Task<Result> RunAsync(string operation, Func<Task<Result>> call, CancellationToken ct)
    {
        if (!Settings.IsComplete)
        {
            LogNotConfigured(logger);
            return Unavailable;
        }

        try
        {
            return await call().ConfigureAwait(false);
        }
        catch (Exception exception) when (
            exception is HttpRequestException or ExecutionRejectedException or JsonException
            || (exception is OperationCanceledException && !ct.IsCancellationRequested))
        {
            LogUnreachable(logger, exception, operation);
            return Unavailable;
        }
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string path, HttpContent? content, CancellationToken ct, bool idempotent = false)
    {
        using var request = new HttpRequestMessage(method, Address(path)) { Content = content };
        if (idempotent)
        {
            request.Options.Set(Idempotent, true);
        }

        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer", await TokenAsync(ct).ConfigureAwait(false));
        var response = await clients.CreateClient(ClientName).SendAsync(request, ct).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            _token = null;
        }

        return response;
    }

    private Uri Address(string path) => new($"{Settings.BaseUrl.TrimEnd('/')}/{path}", UriKind.Absolute);

    // Jeton gardé jusqu'à son expiration, moins une marge.
    private async Task<string> TokenAsync(CancellationToken ct)
    {
        if (_token is { } current && current.ValidUntil > clock.GetUtcNow())
        {
            return current.Value;
        }

        await _tokenGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_token is { } cached && cached.ValidUntil > clock.GetUtcNow())
            {
                return cached.Value;
            }

            var requestedAt = clock.GetUtcNow();
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = Settings.AdminClientId,
                ["client_secret"] = Settings.AdminClientSecret,
            });
            using var response = await clients.CreateClient(ClientName).PostAsync(
                Address($"realms/{Uri.EscapeDataString(Settings.Realm)}/protocol/openid-connect/token"), form, ct)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                LogRefused(logger, "token", (int)response.StatusCode);
                throw new HttpRequestException("The identity provider refused the service account.");
            }

            var token = await response.Content.ReadFromJsonAsync<JsonElement>(ct).ConfigureAwait(false);
            var value = token.GetProperty("access_token").GetString()!;
            _token = new CachedToken(
                value, requestedAt.AddSeconds(token.GetProperty("expires_in").GetInt32()) - TokenMargin);
            return value;
        }
        finally
        {
            _tokenGate.Release();
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Identity provider refused operation {Operation} ({StatusCode})")]
    private static partial void LogRefused(ILogger logger, string operation, int statusCode);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Identity provider did not answer operation {Operation}; a creation may have happened: the account "
            + "is then disabled and must be deleted in the console before creating it again")]
    private static partial void LogUnreachable(ILogger logger, Exception exception, string operation);

    [LoggerMessage(Level = LogLevel.Error, Message = "Identity provider is not configured (Pnmt:Identity)")]
    private static partial void LogNotConfigured(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "An application role is missing in the identity provider")]
    private static partial void LogMissingRole(ILogger logger);

    // Record sans ToString parlant : le jeton ne doit apparaître nulle part.
    private sealed class CachedToken(string value, DateTimeOffset validUntil)
    {
        public string Value { get; } = value;

        public DateTimeOffset ValidUntil { get; } = validUntil;
    }
}
