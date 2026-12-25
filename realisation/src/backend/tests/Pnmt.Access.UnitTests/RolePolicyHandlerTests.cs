using Microsoft.AspNetCore.Authorization;
using Pnmt.Infrastructure.Common.Security;
using Shouldly;

namespace Pnmt.Access.UnitTests;

public sealed class RolePolicyHandlerTests
{
    private static readonly Guid Unit = Guid.CreateVersion7();

    [Theory]
    [InlineData(Role.NationalAdmin, true)]
    [InlineData(Role.InstitutionAdmin, true)]
    [InlineData(Role.LibraryManager, true)]
    [InlineData(Role.Validator, true)]
    [InlineData(Role.DigitizationProvider, true)]
    [InlineData(Role.Supervisor, false)]
    [InlineData(Role.Depositor, false)]
    [InlineData(Role.Reader, false)]
    public void Sensitive_roles_require_a_second_factor(string role, bool sensitive) =>
        Role.RequiresSecondFactor(role).ShouldBe(sensitive);

    [Fact]
    public async Task Usable_admitted_role_succeeds()
    {
        var context = await EvaluateAsync([Role.InstitutionAdmin], mfa: true, new SubjectAssignment(Role.InstitutionAdmin, Unit));

        context.HasSucceeded.ShouldBeTrue();
    }

    [Fact]
    public async Task Admitted_role_blocked_by_the_missing_second_factor_asks_for_it()
    {
        var context = await EvaluateAsync([Role.InstitutionAdmin], mfa: false, new SubjectAssignment(Role.InstitutionAdmin, Unit));

        context.HasSucceeded.ShouldBeFalse();
        context.FailureReasons.ShouldHaveSingleItem().ShouldBeOfType<MfaRequiredFailureReason>();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sensitive_role_that_the_policy_does_not_admit_is_plainly_refused(bool mfa)
    {
        var context = await EvaluateAsync([Role.NationalAdmin], mfa, new SubjectAssignment(Role.Validator, Unit));

        context.HasSucceeded.ShouldBeFalse();
        context.FailureReasons.ShouldBeEmpty();
    }

    [Fact]
    public async Task Non_sensitive_role_stays_usable_next_to_a_blocked_one()
    {
        var context = await EvaluateAsync(
            [Role.InstitutionAdmin, Role.Depositor],
            mfa: false,
            new SubjectAssignment(Role.InstitutionAdmin, Unit),
            new SubjectAssignment(Role.Depositor, ScopeUnitId: null));

        context.HasSucceeded.ShouldBeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Token_role_without_assignment_grants_nothing_and_asks_for_nothing(bool mfa)
    {
        var requirement = new RolePolicyRequirement([Role.NationalAdmin]);
        var http = Requests.Of(Requests.With(), mfa, tokenRoles: [Role.NationalAdmin]);

        var context = await HandleAsync(http, requirement);

        context.HasSucceeded.ShouldBeFalse();
        context.FailureReasons.ShouldBeEmpty();
    }

    private static Task<AuthorizationHandlerContext> EvaluateAsync(
        string[] admitted, bool mfa, params SubjectAssignment[] assignments) =>
        HandleAsync(Requests.Of(Requests.With(assignments), mfa), new RolePolicyRequirement(admitted));

    private static async Task<AuthorizationHandlerContext> HandleAsync(
        Microsoft.AspNetCore.Http.HttpContext http, RolePolicyRequirement requirement)
    {
        var accessor = Requests.Accessor(http);
        var context = new AuthorizationHandlerContext([requirement], http.User, resource: null);

        await new RolePolicyHandler(accessor, new ClaimsCurrentUser(accessor)).HandleAsync(context);

        return context;
    }
}
