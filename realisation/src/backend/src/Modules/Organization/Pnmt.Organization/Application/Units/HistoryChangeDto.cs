namespace Pnmt.Organization.Application.Units;

/// <summary>Valeur d'un attribut avant et après.</summary>
public sealed record HistoryChangeDto(string Field, object? Before, object? After);
