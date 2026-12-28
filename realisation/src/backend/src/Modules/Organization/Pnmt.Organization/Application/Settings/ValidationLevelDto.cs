namespace Pnmt.Organization.Application.Settings;

/// <summary>Niveau du circuit, à la forme du contrat.</summary>
public sealed record ValidationLevelDto(int Order, string? Kind, Guid? UnitId);
