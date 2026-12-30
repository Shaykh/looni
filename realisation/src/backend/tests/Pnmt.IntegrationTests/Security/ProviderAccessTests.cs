using System.Net.Http.Json;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Access;
using Pnmt.IntegrationTests.Fixtures;

using static Pnmt.IntegrationTests.Access.AccessApiFixture;

namespace Pnmt.IntegrationTests.Security;

/// <summary>Un prestataire de numérisation n'a aucun accès à la gestion (US-014, RG-024).</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class ProviderAccessTests(AccessApiFixture api) : IClassFixture<AccessApiFixture>
{
    [Fact]
    public async Task US014_Provider_has_no_management_access()
    {
        var institution = await api.InstitutionAsync();
        using var provider = await api.ActorAsync(new SubjectAssignment(Role.DigitizationProvider, institution.Id));
        var id = Guid.NewGuid();
        var client = provider.Client;

        HttpResponseMessage[] responses =
        [
            await client.GetAsync(Users, Ct),
            await client.PostAsJsonAsync(Users, NewUser(NewEmail(), Grant(Role.Reader)), Ct),
            await client.GetAsync($"{Users}/{id}", Ct),
            await PatchAsync(client, id, new { displayName = "Autre" }, "\"1\""),
            await client.PostAsJsonAsync(Assignments(id), Grant(Role.Reader), Ct),
            await client.DeleteAsync($"{Assignments(id)}/{id}", Ct),
            await client.PostAsJsonAsync(Confirmations, new { assignmentIds = new[] { id } }, Ct),
        ];

        foreach (var response in responses)
        {
            using (response)
            {
                await ReadAsync(response, 403, "access.denied");
            }
        }
    }
}
