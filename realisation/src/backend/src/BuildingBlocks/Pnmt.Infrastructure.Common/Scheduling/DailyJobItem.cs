namespace Pnmt.Infrastructure.Common.Scheduling;

/// <summary>Élément à traiter ; <paramref name="Id"/> sert de curseur de pagination.</summary>
/// <param name="Id">Identifiant de l'élément.</param>
/// <param name="OwnerId">Compte auquel il appartient.</param>
public sealed record DailyJobItem(Guid Id, Guid OwnerId);
