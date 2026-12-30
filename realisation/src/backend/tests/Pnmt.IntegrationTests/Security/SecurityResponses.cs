using System.Net;
using System.Text.Json;
using Shouldly;

namespace Pnmt.IntegrationTests.Security;

internal static class SecurityResponses
{
    public const string Allowed = "200";

    /// <summary>Résultat d'un appel : <c>200</c>, ou le code stable du problem+json.</summary>
    public static async Task<string> OutcomeAsync(this HttpClient client, string path)
    {
        ArgumentNullException.ThrowIfNull(client);

        var ct = TestContext.Current.CancellationToken;
        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), ct);
        if (response.StatusCode == HttpStatusCode.OK)
        {
            return Allowed;
        }

        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json", $"{response.StatusCode} on {path}");
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return problem.RootElement.GetProperty("code").GetString()!;
    }
}
