namespace Pnmt.Access.Domain.Affiliations;

/// <summary>Affiliation par domaine de courriel (RG-035).</summary>
public static class AutomaticAffiliation
{
    /// <summary>
    /// Hypothèse H1 : l'année universitaire N/N+1 commence le 1er septembre N, et l'affiliation expire le
    /// 31 octobre N+1.
    /// </summary>
    /// <param name="today">Date du jour à Abidjan.</param>
    public static DateOnly EndDate(DateOnly today) =>
        new((today.Month >= 9 ? today.Year : today.Year - 1) + 1, 10, 31);
}
