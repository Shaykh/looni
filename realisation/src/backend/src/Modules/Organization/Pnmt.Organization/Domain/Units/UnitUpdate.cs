namespace Pnmt.Organization.Domain.Units;

/// <summary>
/// Modification demandée d'une unité ; une valeur absente (<c>null</c>) n'est pas modifiée. Une chaîne vide
/// efface le sigle, la ville ou le site.
/// </summary>
public sealed record UnitUpdate
{
    public string? Name { get; init; }

    public string? Acronym { get; init; }

    public Guid? ParentId { get; init; }

    public bool? Active { get; init; }

    /// <summary>Date de fin, admise avec une désactivation seulement ; par défaut le jour même.</summary>
    public DateOnly? ValidTo { get; init; }

    public string? City { get; init; }

    public string? Website { get; init; }

    public string? Reason { get; init; }
}
