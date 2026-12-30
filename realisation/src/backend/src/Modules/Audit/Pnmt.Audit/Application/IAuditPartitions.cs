namespace Pnmt.Audit.Application;

/// <summary>Partitions mensuelles du journal d'audit.</summary>
public interface IAuditPartitions
{
    /// <summary>Crée la partition du mois ; sans effet si elle existe.</summary>
    /// <returns>Faux si la partition par défaut contient déjà des lignes de ce mois : elle n'a pas été créée.</returns>
    Task<bool> EnsureAsync(DateOnly month, CancellationToken ct);
}
