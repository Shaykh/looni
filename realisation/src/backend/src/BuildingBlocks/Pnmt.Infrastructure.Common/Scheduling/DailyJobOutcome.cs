namespace Pnmt.Infrastructure.Common.Scheduling;

/// <summary>Issue d'une tentative d'exécution.</summary>
public enum DailyJobOutcome
{
    /// <summary>L'échéance courante est déjà faite.</summary>
    NotDue,

    /// <summary>Une autre instance tient le verrou.</summary>
    Busy,

    /// <summary>Tout est fait ; le jour est marqué.</summary>
    Completed,

    /// <summary>Au moins un élément a échoué : le jour n'est pas marqué.</summary>
    Failed,
}
