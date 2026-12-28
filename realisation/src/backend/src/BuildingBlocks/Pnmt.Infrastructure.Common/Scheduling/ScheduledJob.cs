namespace Pnmt.Infrastructure.Common.Scheduling;

/// <summary>Dernière exécution complète d'une tâche quotidienne (<c>&lt;module&gt;.scheduled_job</c>, DAT §8.8).</summary>
public sealed class ScheduledJob
{
    public const int NameMaxLength = 100;

    public string Name { get; private set; } = string.Empty;

    public DateOnly LastRunOn { get; private set; }
}
