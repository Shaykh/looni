using System.Reflection;
using System.Text.RegularExpressions;
using Pnmt.SharedKernel;
using Shouldly;

namespace Pnmt.ContractTests;

public sealed partial class ErrorCodeCatalogueTests
{
    [Fact]
    public void Error_codes_are_exactly_the_guide_a7_table()
    {
        var guide = File.ReadAllText(RepositoryFiles.DesignGuide);
        var section = Section().Match(guide);
        section.Success.ShouldBeTrue("Section A7 not found in the design guide");
        var documented = Row().Matches(section.Value).Select(match => match.Groups["code"].Value).ToArray();
        documented.ShouldNotBeEmpty();

        var constants = typeof(ErrorCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral)
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToArray();

        var undocumented = constants.Except(documented, StringComparer.Ordinal).ToArray();
        var unimplemented = documented.Except(constants, StringComparer.Ordinal).ToArray();

        undocumented.ShouldBeEmpty($"Codes absent from Guide A7: {string.Join(", ", undocumented)}");
        unimplemented.ShouldBeEmpty($"Guide A7 codes absent from ErrorCodes: {string.Join(", ", unimplemented)}");
        constants.Length.ShouldBe(documented.Length, "duplicated error code");
    }

    [GeneratedRegex(@"^## A7\..*?(?=^## )", RegexOptions.Multiline | RegexOptions.Singleline | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Section();

    [GeneratedRegex(@"^\| `(?<code>[^`]+)` \|", RegexOptions.Multiline | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Row();
}
