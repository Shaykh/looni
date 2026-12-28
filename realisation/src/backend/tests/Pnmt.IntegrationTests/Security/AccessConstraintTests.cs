using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Pnmt.Access.Domain.Affiliations;
using Pnmt.Access.Domain.Roles;
using Pnmt.Access.Domain.Users;
using Pnmt.Access.Infrastructure;
using Pnmt.Infrastructure.Common.Persistence;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.IntegrationTests.Fixtures;
using Shouldly;

namespace Pnmt.IntegrationTests.Security;

/// <summary>Invariants garantis par la base, et leur traduction en codes d'erreur pour les tâches 10 et 11.</summary>
[Trait("Category", "Integration")]
[Collection(ApiTestGroup.Name)]
public sealed class AccessConstraintTests(SecurityApiFixture api) : IClassFixture<SecurityApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(Role.NationalAdmin, false)]
    [InlineData(Role.Validator, true)]
    public async Task One_active_assignment_per_role_and_scope_null_scope_included(string role, bool scoped)
    {
        Guid? scope = scoped ? Guid.CreateVersion7() : null;
        var user = await api.AddUserAsync(Guid.NewGuid().ToString(), new SubjectAssignment(role, scope));
        var again = () => SaveAsync(RoleAssignment.Grant(user, role, scope, null, null, DateTimeOffset.UtcNow));

        await ShouldViolateAsync(again, "user.role-already-assigned");

        await AccessSeed.ExecuteAsync(api.Services, $"UPDATE access.role_assignment SET revoked_at = now() WHERE user_id = {user}");
        await again();
    }

    [Fact]
    public async Task One_pending_affiliation_request_per_institution()
    {
        var user = await api.AddUserAsync(Guid.NewGuid().ToString());
        var institution = Guid.CreateVersion7();
        var submit = (Guid target) => SaveAsync(AffiliationRequest.Submit(
            Guid.CreateVersion7(), user, target, AffiliationStatus.Student, null, null, DateTimeOffset.UtcNow));
        await submit(institution);
        await submit(Guid.CreateVersion7());

        await ShouldViolateAsync(() => submit(institution), "affiliation.request-pending");

        await AccessSeed.ExecuteAsync(
            api.Services, $"UPDATE access.affiliation_request SET status = 'rejected' WHERE user_id = {user}");
        await submit(institution);
    }

    [Fact]
    public async Task Email_is_unique_whatever_its_case()
    {
        var email = $"{Guid.NewGuid():N}@univ.test.invalid";
        var register = (string value) => SaveAsync(
            UserProfile.Create(Guid.NewGuid().ToString(), value, "Compte", DateTimeOffset.UtcNow));
        await register(email);

        await ShouldViolateAsync(() => register(email.ToUpperInvariant()), "user.duplicate-email");
    }

    [Fact]
    public async Task Sensitive_role_cannot_be_stored_without_scope()
    {
        var user = await api.AddUserAsync(Guid.NewGuid().ToString());

        var exception = await Should.ThrowAsync<DbUpdateException>(() => SaveAsync(
            RoleAssignment.Grant(user, Role.InstitutionAdmin, null, null, null, DateTimeOffset.UtcNow)));

        exception.InnerException.ShouldBeOfType<PostgresException>().ConstraintName.ShouldBe("ck_role_assignment_scope");
    }

    [Fact]
    public async Task Reader_cannot_be_stored_with_a_scope()
    {
        var user = await api.AddUserAsync(Guid.NewGuid().ToString());

        var exception = await Should.ThrowAsync<DbUpdateException>(() => SaveAsync(
            RoleAssignment.Grant(user, Role.Reader, Guid.CreateVersion7(), null, null, DateTimeOffset.UtcNow)));

        exception.InnerException.ShouldBeOfType<PostgresException>().ConstraintName
            .ShouldBe("ck_role_assignment_reader_scope");
    }

    [Fact]
    public async Task National_administrator_cannot_be_stored_with_a_scope()
    {
        var user = await api.AddUserAsync(Guid.NewGuid().ToString());

        var exception = await Should.ThrowAsync<DbUpdateException>(() => SaveAsync(
            RoleAssignment.Grant(user, Role.NationalAdmin, Guid.CreateVersion7(), null, null, DateTimeOffset.UtcNow)));

        exception.InnerException.ShouldBeOfType<PostgresException>()
            .ConstraintName.ShouldBe("ck_role_assignment_national_scope");
    }

    private static async Task ShouldViolateAsync(Func<Task> write, string code)
    {
        var exception = await Should.ThrowAsync<DbUpdateException>(write);

        UniqueViolation.Find(exception, AccessConstraints.Errors).ShouldNotBeNull().Code.ShouldBe(code);
    }

    private async Task SaveAsync<TEntity>(TEntity entity)
        where TEntity : class
    {
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AccessDbContext>();
        db.Add(entity);
        await db.SaveChangesAsync(Ct);
    }
}
