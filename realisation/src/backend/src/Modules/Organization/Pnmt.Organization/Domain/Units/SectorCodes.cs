namespace Pnmt.Organization.Domain.Units;

/// <summary>Codes du contrat (<c>sector</c>), utilisés en base et dans l'API.</summary>
public static class SectorCodes
{
    public static string ToCode(this Sector sector) => sector switch
    {
        Sector.Public => "public",
        Sector.Private => "private",
        _ => throw new ArgumentOutOfRangeException(nameof(sector), sector, "Unknown sector."),
    };

    public static Sector Parse(string code) =>
        Enum.GetValues<Sector>().Single(sector => string.Equals(sector.ToCode(), code, StringComparison.Ordinal));
}
