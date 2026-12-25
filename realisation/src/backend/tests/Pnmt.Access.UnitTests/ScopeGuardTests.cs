using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using NSubstitute;
using Pnmt.Access.Infrastructure;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.Organization.Contracts;
using Pnmt.SharedKernel;
using Shouldly;

namespace Pnmt.Access.UnitTests;

public sealed class ScopeGuardTests
{
    private static readonly Guid UniversityA = Guid.CreateVersion7();
    private static readonly Guid UfrOfA = Guid.CreateVersion7();
    private static readonly Guid UniversityB = Guid.CreateVersion7();

    [Fact]
    public async Task Unit_and_descendant_are_in_scope_and_the_rest_is_not()
    {
        var http = Requests.For(Policies.Pol002, Requests.With(new SubjectAssignment(Role.InstitutionAdmin, UniversityA)));

        (await CheckAsync(http, UniversityA)).IsSuccess.ShouldBeTrue();
        (await CheckAsync(http, UfrOfA)).IsSuccess.ShouldBeTrue();
        (await CheckAsync(http, UniversityB)).Error.Code.ShouldBe(ErrorCodes.AccessOutOfScope);
    }

    [Fact]
    public async Task National_admin_covers_every_unit()
    {
        var http = Requests.For(Policies.Pol002, Requests.With(new SubjectAssignment(Role.NationalAdmin, ScopeUnitId: null)));

        (await CheckAsync(http, UniversityB)).IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(Role.Supervisor)]
    [InlineData(Role.Depositor)]
    [InlineData(Role.Reader)]
    public async Task Null_scope_of_another_role_is_not_a_global_access(string role)
    {
        // Endpoint de test : politique qui admet le rôle à portée nulle.
        var http = Requests.For(Policies.Pol034, Requests.With(new SubjectAssignment(role, ScopeUnitId: null)));

        (await CheckAsync(http, UniversityA)).IsFailure.ShouldBeTrue();
    }

    [Fact]
    public async Task Scope_of_a_role_the_policy_does_not_admit_is_ignored()
    {
        var subject = Requests.With(
            new SubjectAssignment(Role.InstitutionAdmin, UniversityA),
            new SubjectAssignment(Role.LibraryManager, UniversityB));
        var http = Requests.For(Policies.Pol002, subject);

        (await CheckAsync(http, UniversityB)).IsFailure.ShouldBeTrue();
    }

    [Fact]
    public async Task National_admin_is_not_global_on_a_policy_that_does_not_admit_it()
    {
        var subject = Requests.With(
            new SubjectAssignment(Role.NationalAdmin, ScopeUnitId: null), new SubjectAssignment(Role.Reader, UniversityA));
        var http = Requests.For(Policies.Pol034, subject);

        (await CheckAsync(http, UniversityB)).IsFailure.ShouldBeTrue();
        (await CheckAsync(http, UniversityA)).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task Scope_of_a_sensitive_role_needs_the_second_factor()
    {
        var http = Requests.For(
            Policies.Pol002, Requests.With(new SubjectAssignment(Role.InstitutionAdmin, UniversityA)), mfa: false);

        (await CheckAsync(http, UniversityA)).IsFailure.ShouldBeTrue();
    }

    [Fact]
    public async Task Refused_outside_an_identifiable_policy()
    {
        var subject = Requests.With(new SubjectAssignment(Role.NationalAdmin, ScopeUnitId: null));

        (await CheckAsync(http: null, UniversityA)).IsFailure.ShouldBeTrue();
        (await CheckAsync(Requests.Of(subject), UniversityA)).IsFailure.ShouldBeTrue();
        (await CheckAsync(Requests.For(Policies.Pol003, subject), UniversityA)).IsFailure.ShouldBeTrue();
        var anonymous = Requests.Of(
            subject, mfa: true, tokenRoles: null, new AuthorizeAttribute(Policies.Pol001), new AllowAnonymousAttribute());
        (await CheckAsync(anonymous, UniversityA)).IsFailure.ShouldBeTrue();
        (await CheckAsync(Requests.For(Policies.Pol001, subject: null), UniversityA)).IsFailure.ShouldBeTrue();
    }

    [Fact]
    public async Task Cumulated_policies_only_keep_the_roles_admitted_by_each()
    {
        var subject = Requests.With(new SubjectAssignment(Role.InstitutionAdmin, UniversityA));
        var http = Requests.Of(
            subject,
            mfa: true,
            tokenRoles: null,
            new AuthorizeAttribute(Policies.Pol002),
            new AuthorizeAttribute(Policies.Pol001));

        (await CheckAsync(http, UniversityA)).IsFailure.ShouldBeTrue();
    }

    private static Task<Result> CheckAsync(HttpContext? http, Guid unit)
    {
        var organization = Substitute.For<IOrganizationModule>();
        organization.IsAncestorOrSelfAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(
                call.ArgAt<Guid>(0) == call.ArgAt<Guid>(1)
                || (call.ArgAt<Guid>(0) == UniversityA && call.ArgAt<Guid>(1) == UfrOfA)));

        return new ScopeGuard(Requests.Accessor(http), organization).CheckAsync(unit, TestContext.Current.CancellationToken);
    }
}
