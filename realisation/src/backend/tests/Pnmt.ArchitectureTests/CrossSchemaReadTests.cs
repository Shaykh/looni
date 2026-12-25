using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Metadata;
using Shouldly;

namespace Pnmt.ArchitectureTests;

/// <summary>
/// Un module ne lit que son schéma, à une exception près : la vue <c>organization.v_unit_descendants</c>
/// (DAT §12). Vérifié sur les modèles EF et sur le SQL écrit dans le code.
/// </summary>
public sealed partial class CrossSchemaReadTests
{
    private const string AllowedView = "organization.v_unit_descendants";

    public static TheoryData<string> ModuleNames() => [.. ArchitectureFixture.Modules];

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Module_models_only_map_their_own_schema_and_the_descendants_view(string module)
    {
        foreach (var factory in ArchitectureFixture.Module(module).GetTypes()
            .Where(type => !type.IsAbstract && type.GetInterfaces().Any(IsDesignTimeFactory)))
        {
            var method = factory.GetInterfaces().Single(IsDesignTimeFactory).GetMethod("CreateDbContext")!;
            using var context = (DbContext)method.Invoke(Activator.CreateInstance(factory), [Array.Empty<string>()])!;

            ForeignObjects(context.Model, module.ToLowerInvariant()).ShouldBeEmpty(factory.Name);
        }
    }

    [Fact]
    public void Model_rule_detects_another_table_of_another_module()
    {
        using var context = new SampleContext(new DbContextOptionsBuilder<SampleContext>()
            .UseNpgsql("Host=design-time.invalid")
            .Options);

        ForeignObjects(context.Model, "access").ShouldBe(["organization.unit", "organization.v_other"], ignoreOrder: true);
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Module_sql_does_not_read_another_schema(string module)
    {
        var root = Path.Combine(ArchitectureFixture.BackendRoot, "src", "Modules", module);
        var violations = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(file => ForeignReferences(File.ReadAllText(file), module.ToLowerInvariant())
                .Select(reference => $"{Path.GetFileName(file)}: {reference}"))
            .ToArray();

        violations.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("SELECT 1 FROM organization.unit_closure", 1)]
    [InlineData("SELECT 1 FROM x JOIN organization.unit AS u ON true", 1)]
    [InlineData("UPDATE audit.audit_entry SET action = ''", 1)]
    [InlineData("SELECT 1 FROM organization.v_unit_descendants", 0)]
    [InlineData("SELECT 1 FROM access.user_profile", 0)]
    public void Sql_rule_detects_another_schema(string sql, int expected) =>
        ForeignReferences(sql, "access").Count().ShouldBe(expected);

    private static bool IsDesignTimeFactory(Type type) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IDesignTimeDbContextFactory<>);

    private static IEnumerable<string> ForeignObjects(IModel model, string schema) => model.GetEntityTypes()
        .SelectMany(entity => new[]
        {
            entity.GetTableName() is { } table ? $"{entity.GetSchema()}.{table}" : null,
            entity.GetViewName() is { } view ? $"{entity.GetViewSchema()}.{view}" : null,
        })
        .OfType<string>()
        .Where(name => !name.StartsWith(schema + ".", StringComparison.Ordinal)
            && !string.Equals(name, AllowedView, StringComparison.Ordinal))
        .Distinct(StringComparer.Ordinal);

    private static IEnumerable<string> ForeignReferences(string source, string schema) => SqlReference().Matches(source)
        .Where(match => !string.Equals(match.Groups["schema"].Value, schema, StringComparison.OrdinalIgnoreCase))
        .Select(match => $"{match.Groups["schema"].Value}.{match.Groups["name"].Value}")
        .Where(name => !string.Equals(name, AllowedView, StringComparison.OrdinalIgnoreCase));

    // Mots-clés SQL en majuscules : la casse évite de prendre les « using » et les codes d'erreur pour du SQL.
    [GeneratedRegex(
        @"\b(?:FROM|JOIN|INTO|UPDATE|REFERENCES|TRUNCATE|TABLE)\s+(?<schema>organization|access|catalog|workflow|rights|ingestion|digitization|discovery|reporting|preservation|notification|audit)\.(?<name>\w+)",
        RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex SqlReference();

    private sealed class SampleContext(DbContextOptions<SampleContext> options) : DbContext(options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Own>().ToTable("mine", "access");
            modelBuilder.Entity<Foreign>().ToTable("unit", "organization");
            modelBuilder.Entity<OtherView>().HasNoKey().ToView("v_other", "organization");
            modelBuilder.Entity<Allowed>().HasNoKey().ToView("v_unit_descendants", "organization");
        }

        private sealed class Own
        {
            public int Id { get; set; }
        }

        private sealed class Foreign
        {
            public int Id { get; set; }
        }

        private sealed class OtherView
        {
            public int Id { get; set; }
        }

        private sealed class Allowed
        {
            public int Id { get; set; }
        }
    }
}
