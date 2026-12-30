using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Pnmt.Infrastructure.Common.Security;
using Shouldly;

namespace Pnmt.ContractTests;

public sealed class PolicyRegistryTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Registry_equals_the_contract_policies()
    {
        var contract = await OpenApiContract.LoadAsync(TestContext.Current.CancellationToken);
        var expected = contract.Select(operation => operation.Policy).Distinct(StringComparer.Ordinal).ToArray();

        var missing = expected.Except(Policies.All, StringComparer.Ordinal).ToArray();
        var unused = Policies.All.Except(expected, StringComparer.Ordinal).ToArray();

        missing.ShouldBeEmpty($"x-policy absent from Policies.All: {string.Join(", ", missing)}");
        unused.ShouldBeEmpty($"Policies.All entries absent from the contract: {string.Join(", ", unused)}");
        Policies.All.Count.ShouldBe(expected.Length);
    }

    [Fact]
    public void Every_policy_is_registered_in_authorization_options()
    {
        var options = factory.Services.GetRequiredService<IOptions<AuthorizationOptions>>().Value;

        Policies.All.Where(policy => options.GetPolicy(policy) is null).ShouldBeEmpty();
    }

    [Fact]
    public void Only_the_policies_of_iteration_01_are_defined()
    {
        var options = factory.Services.GetRequiredService<IOptions<AuthorizationOptions>>().Value;
        string[] withRoles =
        [
            Policies.Pol001, Policies.Pol002, Policies.Pol004, Policies.Pol005, Policies.Pol006, Policies.Pol007,
            Policies.Pol008, Policies.Pol034,
        ];

        // POL-003 : tout utilisateur authentifié, sans autre exigence.
        options.GetPolicy(Policies.Pol003)!.Requirements.ShouldHaveSingleItem()
            .ShouldBeOfType<DenyAnonymousAuthorizationRequirement>();
        foreach (var policy in withRoles)
        {
            options.GetPolicy(policy)!.Requirements.Select(requirement => requirement.GetType()).ShouldBe(
                [typeof(DenyAnonymousAuthorizationRequirement), typeof(RolePolicyRequirement)], policy);
        }

        var others = Policies.All.Except(withRoles, StringComparer.Ordinal).Except([Policies.Pol003], StringComparer.Ordinal).ToArray();
        others.Length.ShouldBe(26);
        foreach (var policy in others)
        {
            options.GetPolicy(policy)!.Requirements.OfType<NotImplementedPolicyRequirement>().ShouldHaveSingleItem(policy);
        }
    }
}
