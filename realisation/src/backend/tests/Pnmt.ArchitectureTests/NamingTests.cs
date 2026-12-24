using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Pnmt.SharedKernel.Messaging;
using Shouldly;

namespace Pnmt.ArchitectureTests;

public sealed partial class NamingTests
{
    [Fact]
    public void Endpoint_classes_end_with_Endpoints() =>
        BadlyNamedEndpoints(ProductionTypes()).ShouldBeEmpty();

    [Fact]
    public void Integration_events_are_versioned_and_live_in_contracts() =>
        BadIntegrationEvents(ProductionTypes()).ShouldBeEmpty();

    [Fact]
    public void Endpoint_naming_rule_detects_violation() =>
        BadlyNamedEndpoints(typeof(RuleSamples).Assembly.GetTypes())
            .ShouldContain(typeof(Samples.Endpoints.BadlyNamedRoutes).FullName!, StringComparer.Ordinal);

    [Fact]
    public void Integration_event_rule_detects_missing_version_and_wrong_project() =>
        BadIntegrationEvents(typeof(RuleSamples).Assembly.GetTypes()).ShouldBe(
            [
                $"{typeof(Samples.Events.UnversionedEvent).FullName}: name must end with V<N>",
                $"{typeof(Samples.Events.UnversionedEvent).FullName}: must be in a Contracts project",
                $"{typeof(Samples.Events.MisplacedEventV1).FullName}: must be in a Contracts project",
            ],
            ignoreOrder: true);

    private static IEnumerable<Type> ProductionTypes() =>
        ArchitectureFixture.Assemblies.Values.SelectMany(assembly => assembly.GetTypes());

    private static string[] BadlyNamedEndpoints(IEnumerable<Type> types) =>
        [.. types
            .Where(type => type is { IsClass: true, IsNested: false }
                && type.GetCustomAttribute<CompilerGeneratedAttribute>() is null
                && EndpointsNamespace().IsMatch(type.Namespace ?? string.Empty)
                && !type.Name.EndsWith("Endpoints", StringComparison.Ordinal))
            .Select(type => type.FullName!)];

    private static string[] BadIntegrationEvents(IEnumerable<Type> types)
    {
        var errors = new List<string>();
        foreach (var type in types.Where(type => type.GetCustomAttribute<IntegrationEventAttribute>() is not null))
        {
            if (!VersionSuffix().IsMatch(type.Name))
            {
                errors.Add($"{type.FullName}: name must end with V<N>");
            }

            if (!type.Assembly.GetName().Name!.EndsWith(".Contracts", StringComparison.Ordinal))
            {
                errors.Add($"{type.FullName}: must be in a Contracts project");
            }
        }

        return [.. errors];
    }

    [GeneratedRegex(@"^Pnmt\..*\.Endpoints(\..*)?$", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex EndpointsNamespace();

    [GeneratedRegex(@"V[1-9]\d*$", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex VersionSuffix();
}
