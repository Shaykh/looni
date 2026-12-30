using System.Net.Http.Json;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

using static Pnmt.IntegrationTests.Access.AccessApiFixture;

namespace Pnmt.IntegrationTests.Access;

/// <summary>Une recopie laissée en file par une API arrêtée est reprise par un worker.</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class IdentitySyncRecoveryTests(AccessApiFixture api) : IClassFixture<AccessApiFixture>
{
    [Fact]
    public async Task US007_A_worker_resumes_the_identity_copy_left_by_a_stopped_api()
    {
        var institution = await api.InstitutionAsync();
        using var admin = await api.InstitutionAdminAsync(institution);
        using var target = await api.ActorAsync(new SubjectAssignment(Role.Depositor, institution.Id));
        api.Identity.Unreachable = true;
        using var assigned = await admin.Client.PostAsJsonAsync(
            Assignments(target.UserId), Grant(Role.Validator, institution.Ufr), Ct);
        await ReadAsync(assigned, 201);

        await api.StopApiAsync();
        api.WorkerIdentity.Accounts.ShouldBeEmpty();
        api.StartWorker("ocr");

        var copied = await Poll.UntilNotNullAsync(() => Task.FromResult(
            api.WorkerIdentity.Accounts.TryGetValue(target.Subject, out var account) && account.Roles.Count > 0
                ? account
                : null));
        copied.Roles.Contains(Role.Validator, StringComparer.Ordinal).ShouldBeTrue();
    }
}
