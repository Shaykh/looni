using Pnmt.SharedKernel;

namespace Pnmt.Access.Domain.Affiliations;

/// <summary>Demande d'affiliation manuelle (RG-036).</summary>
public sealed class AffiliationRequest : AggregateRoot<Guid>
{
    public const int CommentMaxLength = 1000;
    public const int ReasonMaxLength = 1000;

    private AffiliationRequest(Guid id)
        : base(id)
    {
    }

    public Guid UserId { get; private set; }

    public Guid InstitutionId { get; private set; }

    public AffiliationStatus AffiliationStatus { get; private set; }

    /// <summary>Numéro d'étudiant <b>chiffré</b> (D8) : le domaine ne voit jamais le numéro en clair.</summary>
    public byte[]? StudentNumber { get; private set; }

    public string? Comment { get; private set; }

    public AffiliationRequestStatus Status { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    public Guid? DecidedBy { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public DateOnly? EndDate { get; private set; }

    public string? Reason { get; private set; }

    /// <param name="id">Fixé par l'appelant : le numéro chiffré est lié à sa demande (D8).</param>
    public static AffiliationRequest Submit(
        Guid id,
        Guid userId,
        Guid institutionId,
        AffiliationStatus affiliationStatus,
        byte[]? encryptedStudentNumber,
        string? comment,
        DateTimeOffset now) => new(id)
        {
            UserId = userId,
            InstitutionId = institutionId,
            AffiliationStatus = affiliationStatus,
            StudentNumber = encryptedStudentNumber,
            Comment = comment,
            Status = AffiliationRequestStatus.Pending,
            RequestedAt = now,
        };

    /// <summary>Efface le numéro d'étudiant ; la demande reste (RG-039).</summary>
    public void EraseStudentNumber() => StudentNumber = null;

    public void Approve(Guid decidedBy, DateOnly endDate, string? reason, DateTimeOffset now)
    {
        Decide(AffiliationRequestStatus.Approved, decidedBy, reason, now);
        EndDate = endDate;
    }

    public void Reject(Guid decidedBy, string reason, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        Decide(AffiliationRequestStatus.Rejected, decidedBy, reason, now);
    }

    // Une demande n'est décidée qu'une fois ; l'appelant l'a vérifié sous verrou.
    private void Decide(AffiliationRequestStatus status, Guid decidedBy, string? reason, DateTimeOffset now)
    {
        if (Status != AffiliationRequestStatus.Pending)
        {
            throw new InvalidOperationException("The affiliation request has already been decided.");
        }

        Status = status;
        DecidedBy = decidedBy;
        DecidedAt = now;
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }
}
