namespace Pnmt.Organization.Domain.Units;

/// <summary>Codes du contrat, utilisés en base, dans l'API et dans les événements.</summary>
public static class UnitTypeCodes
{
    public static string ToCode(this UnitType type) => type switch
    {
        UnitType.University => "university",
        UnitType.School => "school",
        UnitType.Institute => "institute",
        UnitType.Faculty => "faculty",
        UnitType.Ufr => "ufr",
        UnitType.Department => "department",
        UnitType.Program => "program",
        UnitType.Laboratory => "laboratory",
        UnitType.ResearchTeam => "research_team",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown unit type."),
    };

    public static UnitType Parse(string code) =>
        Enum.GetValues<UnitType>().Single(type => string.Equals(type.ToCode(), code, StringComparison.Ordinal));
}
