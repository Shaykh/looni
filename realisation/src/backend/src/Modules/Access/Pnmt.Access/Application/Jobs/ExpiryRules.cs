namespace Pnmt.Access.Application.Jobs;

/// <summary>Délais des traitements d'échéance.</summary>
public static class ExpiryRules
{
    /// <summary>Préavis avant l'échéance d'une affiliation (RG-038).</summary>
    public const int NoticeDays = 30;

    /// <summary>Conservation du numéro d'étudiant après la décision (RG-039).</summary>
    public const int StudentNumberRetentionDays = 30;

    /// <summary>Les demandes décidées avant cet instant n'ont plus à garder leur numéro.</summary>
    public static DateTimeOffset ErasureThreshold(DateOnly today) => new(
        today.AddDays(1 - StudentNumberRetentionDays).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
}
