using ArchUnitNET.Fluent;
using ArchUnitNET.xUnitV3;
using Shouldly;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace Pnmt.ArchitectureTests;

public sealed class ModuleDependencyTests
{
    private const string PnmtNamespaces = @"^Pnmt(\..*)?$";
    private const string SharedKernel = "Pnmt.SharedKernel";

    public static TheoryData<string, string> ModuleCouples()
    {
        var couples = new TheoryData<string, string>();
        foreach (var module in ArchitectureFixture.Modules)
        {
            foreach (var other in ArchitectureFixture.Modules.Where(other => !string.Equals(other, module, StringComparison.Ordinal)))
            {
                couples.Add(module, other);
            }
        }

        return couples;
    }

    public static TheoryData<string> ModuleNames() => [.. ArchitectureFixture.Modules];

    /// <summary>Garde : sans elle, une règle portant sur un ensemble vide passerait toujours.</summary>
    [Fact]
    public void All_twelve_modules_and_contracts_are_loaded()
    {
        var names = ArchitectureFixture.Assemblies.Keys.Where(name => name.Split('.').Length >= 2).ToArray();
        var modules = names
            .Where(name => ArchitectureFixture.Modules.Contains(name["Pnmt.".Length..], StringComparer.Ordinal))
            .ToArray();
        var contracts = names.Where(name => name.EndsWith(".Contracts", StringComparison.Ordinal)).ToArray();

        ArchitectureFixture.Modules.Count.ShouldBe(12);
        modules.Length.ShouldBe(12);
        contracts.Length.ShouldBe(12);
        foreach (var module in modules)
        {
            ArchitectureFixture.Assemblies[module].GetTypes().ShouldNotBeEmpty(module);
        }

        // Tout assembly PNMT est connu : un 13e module ne doit pas échapper aux règles.
        names.Except(modules, StringComparer.Ordinal).Except(contracts, StringComparer.Ordinal).Order(StringComparer.Ordinal).ShouldBe(
            ["Pnmt.Api", "Pnmt.Infrastructure.Common", SharedKernel, "Pnmt.Workers"]);
    }

    [Theory]
    [MemberData(nameof(ModuleCouples))]
    public void Module_types_do_not_depend_on_another_module_internals(string module, string other)
    {
        // Limité aux espaces de noms PNMT : le code généré par JasperFx porte le même nom de type dans
        // plusieurs assemblies, ce qu'ArchUnitNET confondrait.
        IArchRule rule = Types().That().ResideInAssembly(ArchitectureFixture.Module(module))
            .And().ResideInNamespaceMatching(PnmtNamespaces)
            .Should().NotDependOnAny(
                Types().That().ResideInAssembly(ArchitectureFixture.Module(other))
                    .And().ResideInNamespaceMatching(PnmtNamespaces))
            .WithoutRequiringPositiveResults();

        rule.Check(ArchitectureFixture.Architecture);
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Module_project_only_references_other_modules_through_contracts(string module)
    {
        var (projects, _) = ArchitectureFixture.References($"Pnmt.{module}");

        var forbidden = projects.Intersect(
            ArchitectureFixture.Modules.Where(other => !string.Equals(other, module, StringComparison.Ordinal)).Select(other => $"Pnmt.{other}"),
            StringComparer.Ordinal);

        forbidden.ShouldBeEmpty($"Pnmt.{module} must only reference the Contracts project of another module");
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Contracts_only_depend_on_shared_kernel_and_bcl(string module)
    {
        var (projects, others) = ArchitectureFixture.References($"Pnmt.{module}.Contracts");
        var assemblies = ArchitectureFixture.Contracts(module).GetReferencedAssemblies().Select(name => name.Name!);

        projects.Except([SharedKernel], StringComparer.Ordinal).ShouldBeEmpty();
        others.ShouldBeEmpty();
        assemblies.Where(name => !string.Equals(name, SharedKernel, StringComparison.Ordinal) && !IsBcl(name)).ShouldBeEmpty();
    }

    [Fact]
    public void Shared_kernel_depends_on_no_pnmt_project()
    {
        var (projects, others) = ArchitectureFixture.References(SharedKernel);
        var assemblies = ArchitectureFixture.Assemblies[SharedKernel].GetReferencedAssemblies().Select(name => name.Name!);

        projects.ShouldBeEmpty();
        others.ShouldBeEmpty();
        assemblies.Where(name => !IsBcl(name)).ShouldBeEmpty();
    }

    private static bool IsBcl(string assembly) =>
        assembly is "netstandard" or "mscorlib" or "System"
        || assembly.StartsWith("System.", StringComparison.Ordinal);
}
