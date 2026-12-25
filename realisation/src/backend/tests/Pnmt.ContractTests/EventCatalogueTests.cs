using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Text.RegularExpressions;
using Pnmt.SharedKernel.Messaging;
using Shouldly;

namespace Pnmt.ContractTests;

public sealed partial class EventCatalogueTests
{
    [Fact]
    public void Integration_events_are_listed_in_the_catalogue()
    {
        var assemblies = ContractAssemblies();
        assemblies.Length.ShouldBe(12);

        var uncatalogued = Uncatalogued(assemblies.SelectMany(assembly => assembly.GetTypes()), CatalogueNames());

        uncatalogued.ShouldBeEmpty($"Events missing in the catalogue: {string.Join(", ", uncatalogued)}");
    }

    [Fact]
    public void Catalogue_parser_finds_the_events() => CatalogueNames().Count.ShouldBeGreaterThanOrEqualTo(30);

    [Fact]
    public void Uncatalogued_event_is_detected() =>
        Uncatalogued([typeof(UnknownEventV1), typeof(KnownEventV1)], CatalogueNames())
            .ShouldBe(["sample.unknown.v1"]);

    [Fact]
    public void Serialized_fields_of_every_event_are_those_of_the_catalogue()
    {
        var events = ContractAssemblies()
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsDefined(typeof(IntegrationEventAttribute), inherit: false))
            .ToArray();
        events.ShouldNotBeEmpty();

        var differences = FieldDifferences(events, CatalogueFields());

        differences.ShouldBeEmpty(string.Join(Environment.NewLine, differences));
    }

    [Fact]
    public void Catalogue_parser_finds_the_fields_of_every_event()
    {
        var fields = CatalogueFields();

        fields.Count.ShouldBeGreaterThanOrEqualTo(30);
        fields.Values.ShouldAllBe(names => names.Length > 0);
        fields["organization.unit-updated.v1"].ShouldBe(["unitId", "changes", "previousParentId", "newParentId"]);
    }

    [Theory]
    [InlineData(typeof(RenamedFieldV1))]
    [InlineData(typeof(MissingFieldV1))]
    [InlineData(typeof(ExtraFieldV1))]
    public void Field_that_differs_from_the_catalogue_is_detected(Type type) =>
        FieldDifferences([type], CatalogueFields()).ShouldHaveSingleItem();

    private static Assembly[] ContractAssemblies() =>
        [.. Directory.GetFiles(AppContext.BaseDirectory, "Pnmt.*.Contracts.dll")
            .Select(path => Assembly.Load(new AssemblyName(Path.GetFileNameWithoutExtension(path))))];

    private static string[] FieldDifferences(IEnumerable<Type> types, Dictionary<string, string[]> catalogue)
    {
        // Même règle de nommage que la sérialisation des messages (MessagingSetup).
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        };
        var differences = new List<string>();
        foreach (var type in types)
        {
            var name = type.GetCustomAttribute<IntegrationEventAttribute>()!.Name;
            var expected = catalogue.GetValueOrDefault(name, []);
            var actual = options.GetTypeInfo(type).Properties.Select(property => property.Name).ToArray();
            if (!expected.ToHashSet(StringComparer.Ordinal).SetEquals(actual))
            {
                differences.Add($"{name}: catalogue [{string.Join(", ", expected)}], type [{string.Join(", ", actual)}]");
            }
        }

        return [.. differences];
    }

    // Titre « **`nom`** », puis la liste des champs : « - `champ` (type, classification), ... ».
    private static Dictionary<string, string[]> CatalogueFields()
    {
        var fields = new Dictionary<string, string[]>(StringComparer.Ordinal);
        string? current = null;
        foreach (var line in File.ReadLines(RepositoryFiles.EventCatalogue))
        {
            if (line.StartsWith("**`", StringComparison.Ordinal))
            {
                current = EventName().Match(line).Groups["name"].Value;
            }
            else if (current is not null && line.StartsWith("- ", StringComparison.Ordinal))
            {
                // Les parenthèses portent types et valeurs admises : ce qui reste entre apostrophes est un champ.
                var bare = line;
                for (var previous = string.Empty; !string.Equals(previous, bare, StringComparison.Ordinal);)
                {
                    previous = bare;
                    bare = Parenthesised().Replace(bare, string.Empty);
                }

                fields[current] = [.. FieldName().Matches(bare).Select(match => match.Groups["name"].Value)];
                current = null;
            }
        }

        return fields;
    }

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

    [GeneratedRegex(@"\([^()]*\)", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Parenthesised();

    [GeneratedRegex("`(?<name>[a-z][A-Za-z0-9]*)`", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex FieldName();

    [IntegrationEvent("organization.unit-updated.v1", DataClassification.Internal)]
    private sealed record RenamedFieldV1(Guid UnitId, string[] Changes, Guid? PreviousParentId, Guid? ParentId);

    [IntegrationEvent("organization.unit-updated.v1", DataClassification.Internal)]
    private sealed record MissingFieldV1(Guid UnitId, string[] Changes, Guid? PreviousParentId);

    [IntegrationEvent("organization.unit-updated.v1", DataClassification.Internal)]
    private sealed record ExtraFieldV1(Guid UnitId, string[] Changes, Guid? PreviousParentId, Guid? NewParentId, string Name);

    [IntegrationEvent("sample.unknown.v1", DataClassification.Internal)]
    private sealed class UnknownEventV1;

    [IntegrationEvent("workflow.document-published.v1", DataClassification.Internal)]
    private sealed class KnownEventV1;
}
