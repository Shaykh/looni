using Pnmt.Organization.Domain.Units;
using Shouldly;

namespace Pnmt.Organization.UnitTests;

public sealed class UnitHierarchyTests
{
    // Table de RG-002 et du DAT §8.1, recopiée telle quelle : "racine:type" est un établissement.
    private static readonly Dictionary<string, string[]> Allowed = new(StringComparer.Ordinal)
    {
        ["root:university"] = ["faculty", "ufr", "school", "institute", "laboratory", "research_team"],
        ["root:school"] = ["faculty", "ufr", "school", "institute", "laboratory", "research_team"],
        ["root:institute"] = ["faculty", "ufr", "school", "institute", "laboratory", "research_team"],
        ["faculty"] = ["department", "laboratory", "research_team"],
        ["ufr"] = ["department", "laboratory", "research_team"],
        ["school"] = ["department", "laboratory", "research_team"],
        ["institute"] = ["department", "laboratory", "research_team"],
        ["department"] = ["program", "laboratory", "research_team"],
        ["laboratory"] = ["research_team"],
    };

    public static TheoryData<string, bool, string> Couples()
    {
        var couples = new TheoryData<string, bool, string>();
        foreach (var parent in Enum.GetValues<UnitType>())
        {
            foreach (var child in Enum.GetValues<UnitType>())
            {
                couples.Add(parent.ToCode(), true, child.ToCode());
                couples.Add(parent.ToCode(), false, child.ToCode());
            }
        }

        return couples;
    }

    [Theory]
    [MemberData(nameof(Couples))]
    public void Every_parent_child_couple_follows_the_rg002_table(string parent, bool parentIsRoot, string child)
    {
        var key = parentIsRoot ? $"root:{parent}" : parent;
        var expected = Allowed.TryGetValue(key, out var children) && children.Contains(child, StringComparer.Ordinal);
        var id = Guid.CreateVersion7();
        var unitParent = new UnitParent(id, id, UnitTypeCodes.Parse(parent), parentIsRoot, Active: true);

        UnitHierarchy.IsAllowedChild(unitParent.Type, parentIsRoot, UnitTypeCodes.Parse(child)).ShouldBe(expected);

        var created = OrganizationUnit.CreateChild(unitParent, new NewUnit(UnitTypeCodes.Parse(child), "Unité"), Samples.Now);
        created.IsSuccess.ShouldBe(expected);
        if (!expected)
        {
            created.Error.Code.ShouldBe("organization.invalid-parent-type");
        }
    }

    [Fact]
    public void Type_codes_are_those_of_the_contract() =>
        Enum.GetValues<UnitType>().Select(type => type.ToCode()).ShouldBe(
            ["university", "school", "institute", "faculty", "ufr", "department", "program", "laboratory", "research_team"]);
}
