namespace Pnmt.Access.Application.Affiliations;

public static class AffiliationLimits
{
    /// <summary>Une affiliation fixée par un administrateur dure 5 ans au plus (RG-036).</summary>
    public static DateOnly LatestEndDate(DateOnly today) => today.AddYears(5);
}
