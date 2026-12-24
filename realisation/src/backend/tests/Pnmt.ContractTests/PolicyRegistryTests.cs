using Microsoft.AspNetCore.Authorization;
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
}
