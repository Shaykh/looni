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

    /// <summary>Un administrateur a avancé la date de fin : la connexion ne la repousse plus (RG-035).</summary>
    public bool EndDateBroughtForward { get; private set; }

    /// <summary>Date de fin dont l'échéance a déjà été publiée.</summary>
    public DateOnly? ExpiryPublishedFor { get; private set; }

    /// <summary>Dates de fin pour lesquelles le préavis a été publié : un par date (RG-038).</summary>
    public IList<DateOnly> ExpiryNoticeEndDates { get; private set; } = [];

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

    /// <summary>Renouvellement automatique (RG-035) : l'échéance ne recule jamais, le statut est conservé.</summary>
    /// <returns>Vrai si l'échéance a été repoussée.</returns>
    public bool Renew(DateOnly endDate)
    {
        if (EndDateBroughtForward || EndDate is not { } current || current >= endDate)
        {
            return false;
        }

        EndDate = endDate;
        return true;
    }

    /// <returns>Vrai si le statut ou la date de fin a changé ; une valeur absente ne change rien.</returns>
    public bool Change(AffiliationStatus? status, DateOnly? endDate)
    {
        var changed = (status is { } newStatus && newStatus != Status) || (endDate is not null && endDate != EndDate);
        // Une date avancée est respectée ; une date plus tardive rétablit le renouvellement.
        if (endDate is { } next && EndDate is { } current && next != current)
        {
            EndDateBroughtForward = next < current;
        }

        Status = status ?? Status;
        EndDate = endDate ?? EndDate;
        return changed;
    }

    public void Revoke(DateTimeOffset now) => RevokedAt = now;

    public void MarkExpiryPublished(DateOnly endDate) => ExpiryPublishedFor = endDate;

    public void MarkExpiryNotified(DateOnly endDate) => ExpiryNoticeEndDates.Add(endDate);
}
