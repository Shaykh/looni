using System.Text.RegularExpressions;
using ArchUnitNET.Domain;
using ArchUnitNET.Fluent;
using ArchUnitNET.xUnitV3;
using Shouldly;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace Pnmt.ArchitectureTests;

public sealed class LayerDependencyTests
{
    private const string SamplesRoot = "Pnmt.ArchitectureTests.Samples";
    private const string Application = @"^Pnmt\..*\.Application(\..*)?$";

    private const string ForbiddenInApplication = @"^Pnmt\..*\.(Infrastructure|Endpoints)(\..*)?$";

    public static TheoryData<string> ModuleNames() => [.. ArchitectureFixture.Modules];

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Domain_only_depends_on_shared_kernel_its_own_domain_and_bcl(string module) =>
        DomainRule($"Pnmt.{module}").Check(ArchitectureFixture.Architecture);

    [Fact]
    public void Application_does_not_depend_on_infrastructure_or_endpoints() =>
        ApplicationRule().Check(ArchitectureFixture.Architecture);

    /// <summary>Les couches sont vides en 00 : les règles sont éprouvées sur des violations volontaires.</summary>
    [Theory]
    [InlineData("DomainUsingInfrastructure")]
    [InlineData("DomainUsingAspNetCore")]
    [InlineData("DomainUsingEntityFrameworkCore")]
    [InlineData("DomainUsingWolverine")]
    [InlineData("DomainUsingInfrastructureCommon")]
    public void Domain_rule_detects_violation(string sample) =>
        Violations(DomainRule(SamplesRoot)).ShouldContain(sample, StringComparer.Ordinal);

    [Fact]
    public void Domain_rule_accepts_shared_kernel_own_domain_and_bcl() =>
        Violations(DomainRule(SamplesRoot)).ShouldNotContain("DomainUsingAllowedTypes", StringComparer.Ordinal);

    [Theory]
    [InlineData("ApplicationUsingInfrastructure")]
    [InlineData("ApplicationUsingEndpoints")]
    public void Application_rule_detects_violation(string sample) => Violations(ApplicationRule()).ShouldContain(sample, StringComparer.Ordinal);

    [Fact]
    public void Application_rule_accepts_infrastructure_common() =>
        Violations(ApplicationRule()).ShouldNotContain("ApplicationUsingInfrastructureCommon", StringComparer.Ordinal);

    /// <summary>Liste blanche (DAT §4.3) : tout espace de noms non listé est interdit.</summary>
    private static ArchRule<IType> DomainRule(string root)
    {
        var domain = $@"{Regex.Escape(root)}\.Domain";
        return Rule(
            $@"^{domain}(\..*)?$",
            $@"^(?!(Pnmt\.SharedKernel|{domain}|System|Microsoft\.CSharp)(\.|$)).+");
    }

    private static ArchRule<IType> ApplicationRule() => Rule(Application, ForbiddenInApplication);

    private static ArchRule<IType> Rule(string layer, string forbidden) =>
        Types().That().ResideInNamespaceMatching(layer)
            .Should().NotDependOnAny(Types(true).That().ResideInNamespaceMatching(forbidden))
            .WithoutRequiringPositiveResults();

    private static string[] Violations(ArchRule<IType> rule) =>
        [.. rule.Evaluate(RuleSamples.Architecture)
            .Where(result => !result.Passed)
            .Select(result => result.Description.Split(' ')[0].Split('.')[^1])];
}
