using System.Reflection;
using System.Text.RegularExpressions;
using Pnmt.SharedKernel.Messaging;
using Shouldly;

namespace Pnmt.ContractTests;

public sealed partial class EventCatalogueTests
{
    [Fact]
    public void Integration_events_are_listed_in_the_catalogue()
    {
        var assemblies = Directory.GetFiles(AppContext.BaseDirectory, "Pnmt.*.Contracts.dll")
            .Select(path => Assembly.Load(new AssemblyName(Path.GetFileNameWithoutExtension(path))))
            .ToArray();
        assemblies.Length.ShouldBe(12);

        var uncatalogued = Uncatalogued(assemblies.SelectMany(assembly => assembly.GetTypes()), CatalogueNames());

        uncatalogued.ShouldBeEmpty($"Events missing in the catalogue: {string.Join(", ", uncatalogued)}");
    }

    [Fact]
    public void Catalogue_parser_finds_the_events() => CatalogueNames().Count.ShouldBeGreaterThanOrEqualTo(29);

    [Fact]
    public void Uncatalogued_event_is_detected() =>
        Uncatalogued([typeof(UnknownEventV1), typeof(KnownEventV1)], CatalogueNames())
            .ShouldBe(["sample.unknown.v1"]);

    private static string[] Uncatalogued(IEnumerable<Type> types, HashSet<string> catalogue) =>
        [.. types
            .Select(type => type.GetCustomAttribute<IntegrationEventAttribute>()?.Name)
            .OfType<string>()
            .Where(name => !catalogue.Contains(name))];

    private static HashSet<string> CatalogueNames() =>
        EventName().Matches(File.ReadAllText(RepositoryFiles.EventCatalogue))
            .Select(match => match.Groups["name"].Value)
            .ToHashSet(StringComparer.Ordinal);

    [GeneratedRegex(@"`(?<name>[a-z][a-z-]*\.[a-z][a-z-]*\.v\d+)`", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex EventName();

    [IntegrationEvent("sample.unknown.v1", DataClassification.Internal)]
    private sealed class UnknownEventV1;

    [IntegrationEvent("workflow.document-published.v1", DataClassification.Internal)]
    private sealed class KnownEventV1;
}
