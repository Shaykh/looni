namespace Pnmt.Organization.Domain.Disciplines;

/// <summary>Parent demandé, avec ses ancêtres, lus sous le verrou du référentiel.</summary>
public sealed record DisciplineParent(Guid Id, IReadOnlyCollection<Guid> AncestorIds);
