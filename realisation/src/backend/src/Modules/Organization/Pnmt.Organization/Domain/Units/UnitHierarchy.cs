namespace Pnmt.Organization.Domain.Units;

/// <summary>
/// Types de parents autorisés (RG-002, DAT §8.1). <c>school</c> et <c>institute</c> existent comme établissement
/// (racine) et comme unité : le caractère racine du parent distingue les deux.
/// </summary>
public static class UnitHierarchy
{
    public static bool IsInstitutionType(UnitType type) =>
        type is UnitType.University or UnitType.School or UnitType.Institute;

    public static bool IsAllowedChild(UnitType parentType, bool parentIsRoot, UnitType child)
    {
        if (parentIsRoot)
        {
            return IsInstitutionType(parentType) && child is UnitType.Faculty or UnitType.Ufr or UnitType.School
                or UnitType.Institute or UnitType.Laboratory or UnitType.ResearchTeam;
        }

        return parentType switch
        {
            UnitType.Faculty or UnitType.Ufr or UnitType.School or UnitType.Institute =>
                child is UnitType.Department or UnitType.Laboratory or UnitType.ResearchTeam,
            UnitType.Department => child is UnitType.Program or UnitType.Laboratory or UnitType.ResearchTeam,
            UnitType.Laboratory => child is UnitType.ResearchTeam,
            _ => false,
        };
    }
}
