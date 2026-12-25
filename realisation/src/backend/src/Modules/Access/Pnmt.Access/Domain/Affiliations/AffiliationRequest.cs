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

    public static AffiliationRequest Submit(
        Guid userId,
        Guid institutionId,
        AffiliationStatus affiliationStatus,
        byte[]? encryptedStudentNumber,
        string? comment,
        DateTimeOffset now) => new(Guid.CreateVersion7())
        {
            UserId = userId,
            InstitutionId = institutionId,
            AffiliationStatus = affiliationStatus,
            StudentNumber = encryptedStudentNumber,
            Comment = comment,
            Status = AffiliationRequestStatus.Pending,
            RequestedAt = now,
        };
}
