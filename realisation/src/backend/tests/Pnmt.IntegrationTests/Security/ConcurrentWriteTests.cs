using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

namespace Pnmt.IntegrationTests.Security;

/// <summary>Deux écritures sur la même version de ligne (Guide A6).</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class ConcurrentWriteTests(SecurityApiFixture api) : IClassFixture<SecurityApiFixture>
{
    [Fact]
    public async Task Second_writer_of_the_same_version_gets_412_concurrency_stale()
    {
        var ct = TestContext.Current.CancellationToken;
        var subject = Guid.NewGuid().ToString();
        var user = await api.AddUserAsync(subject);
        using var client = api.CreateClient(api.Tokens.Create(subject));

        var responses = await Task.WhenAll(
            client.PostAsJsonAsync(SecurityEndpoints.Names, new RenameForTest(user, "Premier"), ct),
            client.PostAsJsonAsync(SecurityEndpoints.Names, new RenameForTest(user, "Second"), ct));

        responses.Select(response => response.StatusCode).ShouldBe(
            [HttpStatusCode.OK, HttpStatusCode.PreconditionFailed], ignoreOrder: true);
        var refused = responses.Single(response => response.StatusCode == HttpStatusCode.PreconditionFailed);
        using var problem = JsonDocument.Parse(await refused.Content.ReadAsStringAsync(ct));
        problem.RootElement.GetProperty("code").GetString().ShouldBe("concurrency.stale");
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }
}
