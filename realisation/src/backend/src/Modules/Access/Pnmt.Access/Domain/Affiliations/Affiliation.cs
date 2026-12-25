using Pnmt.SharedKernel;

namespace Pnmt.Access.Domain.Affiliations;

/// <summary>Lien d'un compte à un établissement (Sécurité §3.2).</summary>
public sealed class Affiliation : Entity<Guid>
{
    private Affiliation(Guid id)
        : base(id)
    {
    }

    public Guid UserId { get; private set; }

    public Guid InstitutionId { get; private set; }

    public AffiliationStatus Status { get; private set; }

    public AffiliationSource Source { get; private set; }

    public DateOnly StartDate { get; private set; }

    /// <summary>Dernier jour de validité.</summary>
    public DateOnly? EndDate { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public static Affiliation Create(
        Guid userId,
        Guid institutionId,
        AffiliationStatus status,
        AffiliationSource source,
        DateOnly startDate,
        DateOnly? endDate) => new(Guid.CreateVersion7())
        {
            UserId = userId,
            InstitutionId = institutionId,
            Status = status,
            Source = source,
            StartDate = startDate,
            EndDate = endDate,
        };
}
