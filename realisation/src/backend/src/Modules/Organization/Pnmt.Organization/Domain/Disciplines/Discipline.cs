using Pnmt.SharedKernel;

namespace Pnmt.Organization.Domain.Disciplines;

/// <summary>
/// Discipline du référentiel national (RG-009). Jamais supprimée. L'unicité du code est garantie par la base.
/// </summary>
public sealed class Discipline : AggregateRoot<Guid>
{
    public const int CodeMaxLength = 30;
    public const int LabelMaxLength = 200;

    private Discipline(Guid id)
        : base(id)
    {
    }

    public Guid? ParentId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Label { get; private set; } = string.Empty;

    public bool Active { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <param name="code">Code national.</param>
    /// <param name="label">Libellé.</param>
    /// <param name="parentId">Parent demandé.</param>
    /// <param name="parent">Parent lu en base ; absent s'il n'existe pas.</param>
    /// <param name="active">Proposée à la saisie.</param>
    /// <param name="now">Instant de la création.</param>
    public static Result<Discipline> Create(
        string code, string label, Guid? parentId, DisciplineParent? parent, bool active, DateTimeOffset now)
    {
        var discipline = new Discipline(Guid.CreateVersion7()) { CreatedAt = now };
        var result = discipline.Update(code, label, parentId, parent, active, now);
        return result.IsFailure ? result.Error : discipline;
    }

    /// <inheritdoc cref="Create"/>
    public Result Update(
        string code, string label, Guid? parentId, DisciplineParent? parent, bool active, DateTimeOffset now)
    {
        var errors = new FieldErrors();
        var trimmedCode = errors.Required("code", code, CodeMaxLength);
        var trimmedLabel = errors.Required("label", label, LabelMaxLength);
        if (parentId is not null)
        {
            if (parent is null || parent.Id != parentId)
            {
                errors.Add("parentId", "Discipline parente introuvable.");
            }
            else if (parent.Id == Id || parent.AncestorIds.Contains(Id))
            {
                errors.Add("parentId", "Une discipline ne peut pas être rattachée sous elle-même.");
            }
        }

        if (errors.Any)
        {
            return OrganizationErrors.Invalid(errors.ToDictionary());
        }

        Code = trimmedCode;
        Label = trimmedLabel;
        ParentId = parentId;
        Active = active;
        UpdatedAt = now;
        return Result.Success();
    }
}
