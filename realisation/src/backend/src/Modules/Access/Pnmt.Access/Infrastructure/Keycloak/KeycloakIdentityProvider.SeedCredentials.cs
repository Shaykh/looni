using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Pnmt.Access.Application.Identity;
using Pnmt.Access.Domain;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Infrastructure.Keycloak;

public sealed partial class KeycloakIdentityProvider : ISeedCredentials
{
    public async Task<Result<bool>> HasPasswordAsync(string externalId, CancellationToken ct = default)
    {
        var found = false;
        var result = await RunAsync("read-credentials", async () =>
        {
            using var response = await SendAsync(HttpMethod.Get, User(externalId) + "/credentials", content: null, ct)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return Refused("read-credentials", response);
            }

            var credentials = await response.Content.ReadFromJsonAsync<JsonElement[]>(ct).ConfigureAwait(false);
            found = credentials!.Any(credential =>
                string.Equals(credential.GetProperty("type").GetString(), "password", StringComparison.Ordinal));
            return Result.Success();
        }, ct).ConfigureAwait(false);

        return result.IsSuccess ? found : result.Error;
    }

    public Task<Result> SetPasswordAsync(string externalId, string password, CancellationToken ct = default) =>
        RunAsync("set-password", async () =>
        {
            using var read = await SendAsync(HttpMethod.Get, User(externalId), content: null, ct).ConfigureAwait(false);
            if (!read.IsSuccessStatusCode)
            {
                return Refused("set-password", read);
            }

            var user = (await read.Content.ReadFromJsonAsync<JsonObject>(ct).ConfigureAwait(false))!;
            user["emailVerified"] = true;
            using var verified = await SendAsync(HttpMethod.Put, User(externalId), JsonContent.Create(user), ct)
                .ConfigureAwait(false);
            if (!verified.IsSuccessStatusCode)
            {
                return Refused("set-password", verified);
            }

            // En dernier : la présence du mot de passe marque le compte comme terminé.
            var credential = new JsonObject { ["type"] = "password", ["value"] = password, ["temporary"] = false };
            using var written = await SendAsync(
                HttpMethod.Put, User(externalId) + "/reset-password", JsonContent.Create(credential), ct)
                .ConfigureAwait(false);
            if (written.IsSuccessStatusCode)
            {
                return Result.Success();
            }

            var refused = Refused("set-password", written);
            return written.StatusCode == HttpStatusCode.BadRequest
                ? AccessErrors.Invalid("password", "Mot de passe refusé par la politique du fournisseur d'identité.")
                : refused;
        }, ct);
}
