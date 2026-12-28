using System.Text;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;
using static Pnmt.IntegrationTests.Access.AccessApiFixture;

namespace Pnmt.IntegrationTests.Access;

/// <summary>Requête que la liaison ne sait pas lire (REV-01-033).</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class UnreadableRequestTests(UnreadableRequestFixture api) : IClassFixture<UnreadableRequestFixture>
{
    private const string Marker = "VALEURRECUE";

    [Theory]
    [InlineData("POST", "", """{"email":"VALEURRECUE",""", "application/json", "application/json", 400)]
    [InlineData("POST", "", """{"accountEndDate":"31/12/VALEURRECUE"}""", "application/json", "application/json", 400)]
    [InlineData("POST", "", """{"roleAssignments":[{"role":"reader","scopeUnitId":"VALEURRECUE"}]}""", "application/json", "application/json", 400)]
    [InlineData("POST", "", """{"accountEndDate":"VALEURRECUE"}""", "application/json", "text/html", 400)]
    [InlineData("POST", "", "VALEURRECUE", "text/plain", "application/json", 415)]
    [InlineData("GET", "?unitId=VALEURRECUE", null, null, "application/json", 400)]
    [InlineData("GET", "?page=VALEURRECUE", null, null, "application/json", 400)]
    public async Task Unreadable_request_is_a_problem_without_the_received_value(
        string method, string query, string? body, string? contentType, string accept, int status)
    {
        var subject = Guid.NewGuid().ToString();
        await AccessSeed.AddUserAsync(api.Services, subject, new SubjectAssignment(Role.NationalAdmin, ScopeUnitId: null));
        using var client = api.CreateClient(api.Tokens.Create(subject, acr: "mfa"));
        using var request = new HttpRequestMessage(new HttpMethod(method), Users + query);
        request.Headers.Accept.ParseAdd(accept);
        if (body is not null)
        {
            request.Content = new StringContent(body, Encoding.UTF8, contentType!);
        }

        using var response = await client.SendAsync(request, Ct);

        var text = await response.Content.ReadAsStringAsync(Ct);
        await ReadAsync(response, status, "request.invalid");
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        text.ShouldNotContain(Marker);
        var logs = api.Logs;
        logs.ShouldContain(line => line.Contains("Microsoft.AspNetCore", StringComparison.Ordinal));
        logs.Where(line => line.Contains(Marker, StringComparison.Ordinal)).ShouldBeEmpty();
    }
}
