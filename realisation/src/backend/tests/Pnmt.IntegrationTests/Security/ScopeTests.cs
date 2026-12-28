using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Pnmt.Access.Application.Subjects;
using Pnmt.Access.Contracts;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

namespace Pnmt.IntegrationTests.Security;

/// <summary>Garde de portée (dans un handler Wolverine) et filtrage des listes, sur l'arbre réel des unités.</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class ScopeTests(SecurityApiFixture api) : IClassFixture<SecurityApiFixture>
{
    private const string OutOfScope = "access.out-of-scope";
    private const string Allowed = SecurityResponses.Allowed;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(Policies.Pol002)]
    [InlineData(Policies.Pol004)]
    [InlineData(Policies.Pol005)]
    [InlineData(Policies.Pol007)]
    [InlineData(Policies.Pol008)]
    public async Task Scope_covers_the_unit_and_its_descendants_only(string policy)
    {
        var a = await api.AddInstitutionAsync();
        var b = await api.AddInstitutionAsync();
        using var client = await SignInAsync(new SubjectAssignment(Role.InstitutionAdmin, a.Ufr));

        (await client.OutcomeAsync(SecurityEndpoints.Scope(policy, a.Ufr))).ShouldBe(Allowed);
        (await client.OutcomeAsync(SecurityEndpoints.Scope(policy, a.Department))).ShouldBe(Allowed);
        (await client.OutcomeAsync(SecurityEndpoints.Scope(policy, a.University))).ShouldBe(OutOfScope);
        (await client.OutcomeAsync(SecurityEndpoints.Scope(policy, b.University))).ShouldBe(OutOfScope);
        (await client.OutcomeAsync(SecurityEndpoints.Scope(policy, Guid.CreateVersion7()))).ShouldBe(OutOfScope);
    }

    [Fact]
    public async Task Scope_of_another_role_of_the_same_account_gives_nothing()
    {
        var a = await api.AddInstitutionAsync();
        var b = await api.AddInstitutionAsync();
        using var client = await SignInAsync(
            new SubjectAssignment(Role.InstitutionAdmin, a.University),
            new SubjectAssignment(Role.LibraryManager, b.University),
            new SubjectAssignment(Role.Supervisor, ScopeUnitId: null));

        (await client.OutcomeAsync(SecurityEndpoints.Scope(Policies.Pol002, a.Department))).ShouldBe(Allowed);
        (await client.OutcomeAsync(SecurityEndpoints.Scope(Policies.Pol002, b.University))).ShouldBe(OutOfScope);
        (await client.OutcomeAsync(SecurityEndpoints.Scope(Policies.Pol002, b.Department))).ShouldBe(OutOfScope);
    }

    [Fact]
    public async Task National_admin_covers_every_unit()
    {
        var a = await api.AddInstitutionAsync();
        using var client = await SignInAsync(new SubjectAssignment(Role.NationalAdmin, ScopeUnitId: null));

        (await client.OutcomeAsync(SecurityEndpoints.Scope(Policies.Pol002, a.Department))).ShouldBe(Allowed);
    }

    [Fact]
    public async Task List_is_filtered_in_sql_to_the_descendants_of_the_scopes()
    {
        var a = await api.AddInstitutionAsync();
        var b = await api.AddInstitutionAsync();
        var inUfr = await AssignmentAsync(new SubjectAssignment(Role.Validator, a.Ufr));
        var inDepartment = await AssignmentAsync(new SubjectAssignment(Role.Validator, a.Department));
        var above = await AssignmentAsync(new SubjectAssignment(Role.Validator, a.University));
        var elsewhere = await AssignmentAsync(new SubjectAssignment(Role.Validator, b.Ufr));
        var unscoped = await AssignmentAsync(new SubjectAssignment(Role.Depositor, ScopeUnitId: null));

        using var client = await SignInAsync(new SubjectAssignment(Role.InstitutionAdmin, a.Ufr));
        var list = await ListAsync(client, Policies.Pol004);

        // La propre affectation de l'administrateur porte sur l'UFR : elle est visible aussi.
        list.Ids.Count.ShouldBe(3);
        list.Ids.ShouldContain(inUfr);
        list.Ids.ShouldContain(inDepartment);
        list.Sql.ShouldContain("organization.v_unit_descendants");
        list.Sql.ShouldContain("ANY");

        using var national = await SignInAsync(new SubjectAssignment(Role.NationalAdmin, ScopeUnitId: null));
        var everything = (await ListAsync(national, Policies.Pol004)).Ids;
        foreach (var id in new[] { inUfr, inDepartment, above, elsewhere, unscoped })
        {
            everything.ShouldContain(id);
        }
    }

    [Fact]
    public async Task List_without_any_scope_is_empty()
    {
        await AssignmentAsync(new SubjectAssignment(Role.Depositor, ScopeUnitId: null));
        using var client = await SignInAsync(new SubjectAssignment(Role.Reader, ScopeUnitId: null));

        (await ListAsync(client, Policies.Pol034)).Ids.ShouldBeEmpty();
    }

    [Fact]
    public async Task Guard_refuses_outside_an_http_request()
    {
        await using var scope = api.Services.CreateAsyncScope();

        var result = await scope.ServiceProvider.GetRequiredService<IScopeGuard>().CheckAsync(Guid.CreateVersion7(), Ct);

        result.Error.Code.ShouldBe(OutOfScope);
    }

    [Fact]
    public async Task Worker_has_no_user_and_can_invalidate_the_shared_cache()
    {
        var worker = api.StartWorker("background");
        await using var scope = worker.CreateAsyncScope();
        var user = scope.ServiceProvider.GetRequiredService<ICurrentUser>();

        user.UserId.ShouldBeNull();
        user.UsableRoles.ShouldBeEmpty();
        user.Affiliations.ShouldBeEmpty();
        (await scope.ServiceProvider.GetRequiredService<IScopeGuard>().CheckAsync(Guid.CreateVersion7(), Ct))
            .IsFailure.ShouldBeTrue();
        await worker.GetRequiredService<ISubjectCache>().InvalidateAsync(Guid.NewGuid().ToString(), Ct);
    }

    [Fact]
    public async Task Facade_returns_display_names_of_known_users()
    {
        var user = await api.AddUserAsync(Guid.NewGuid().ToString());

        var names = await api.Services.GetRequiredService<IAccessModule>()
            .GetUserDisplayNamesAsync([user, Guid.CreateVersion7()], Ct);

        names.ShouldHaveSingleItem().Value.ShouldBe("Compte de test");
        names.ContainsKey(user).ShouldBeTrue();
    }

    private async Task<HttpClient> SignInAsync(params SubjectAssignment[] assignments)
    {
        var subject = Guid.NewGuid().ToString();
        await api.AddUserAsync(subject, assignments);
        return api.CreateClient(api.Tokens.Create(subject, acr: "mfa"));
    }

    private async Task<Guid> AssignmentAsync(SubjectAssignment assignment)
    {
        var user = await api.AddUserAsync(Guid.NewGuid().ToString(), assignment);
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<Pnmt.Access.Infrastructure.AccessDbContext>();
        return db.RoleAssignments.Single(a => a.UserId == user).Id;
    }

    private static async Task<ScopedList> ListAsync(HttpClient client, string policy) =>
        (await client.GetFromJsonAsync<ScopedList>(SecurityEndpoints.List(policy), Ct))!;
}
