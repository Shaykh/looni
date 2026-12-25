using Pnmt.SharedKernel;

namespace Pnmt.Organization.Domain.Units;

/// <summary>
/// Établissement (racine) ou unité (RG-001 à RG-005). Jamais supprimée. Les faits sur l'arbre (parent, cycle,
/// enfants actifs) sont fournis par l'appelant, qui les lit sous le verrou de l'arbre.
/// </summary>
public sealed class OrganizationUnit : AggregateRoot<Guid>
{
    public const int NameMaxLength = 300;
    public const int AcronymMaxLength = 30;
    public const int CityMaxLength = 100;
    public const int WebsiteMaxLength = 2048;
    public const int ReasonMaxLength = 1000;

    private readonly List<UnitHistoryEntry> _history = [];

    private OrganizationUnit(Guid id)
        : base(id)
    {
    }

    public Guid? ParentId { get; private set; }

    /// <summary>Établissement racine ; lui-même pour un établissement.</summary>
    public Guid InstitutionId { get; private set; }

    public UnitType Type { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? Acronym { get; private set; }

    public Sector? Sector { get; private set; }

    public string? City { get; private set; }

    public string? Website { get; private set; }

    public bool Active { get; private set; }

    public DateOnly ValidFrom { get; private set; }

    public DateOnly? ValidTo { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Jeton de concurrence (ETag).</summary>
    public uint Version { get; private set; }

    public bool IsRoot => ParentId is null;

    /// <summary>Entrées ajoutées, et celles chargées par l'appelant.</summary>
    public IReadOnlyCollection<UnitHistoryEntry> History => _history;

    public UnitParent AsParent() => new(Id, InstitutionId, Type, IsRoot, Active);

    public static Result<OrganizationUnit> CreateInstitution(NewInstitution definition, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(definition);

        var errors = new FieldErrors();
        if (!UnitHierarchy.IsInstitutionType(definition.Type))
        {
            errors.Add("type", "Un établissement est une université, une école ou un institut.");
        }

        if (!Enum.IsDefined(definition.Sector))
        {
            errors.Add("sector", "Secteur inconnu.");
        }

        var name = errors.Required("name", definition.Name, NameMaxLength);
        var acronym = errors.Required("acronym", definition.Acronym, AcronymMaxLength);
        var city = errors.Optional("city", definition.City, CityMaxLength);
        var website = errors.Optional("website", definition.Website, WebsiteMaxLength);
        if (errors.Any)
        {
            return OrganizationErrors.Invalid(errors.ToDictionary());
        }

        var id = Guid.CreateVersion7();
        return new OrganizationUnit(id)
        {
            InstitutionId = id,
            Type = definition.Type,
            Name = name,
            Acronym = acronym,
            Sector = definition.Sector,
            City = city,
            Website = website,
            Active = true,
            ValidFrom = DateOf(now),
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    public static Result<OrganizationUnit> CreateChild(UnitParent parent, NewUnit definition, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(definition);

        if (!UnitHierarchy.IsAllowedChild(parent.Type, parent.IsRoot, definition.Type))
        {
            return OrganizationErrors.InvalidParentType;
        }

        var errors = new FieldErrors();
        if (!parent.Active)
        {
            errors.Add("parentId", "L'unité parente est désactivée.");
        }

        var name = errors.Required("name", definition.Name, NameMaxLength);
        var acronym = errors.Optional("acronym", definition.Acronym, AcronymMaxLength);
        if (errors.Any)
        {
            return OrganizationErrors.Invalid(errors.ToDictionary());
        }

        return new OrganizationUnit(Guid.CreateVersion7())
        {
            ParentId = parent.Id,
            InstitutionId = parent.InstitutionId,
            Type = definition.Type,
            Name = name,
            Acronym = acronym,
            Active = true,
            ValidFrom = definition.ValidFrom ?? DateOf(now),
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    /// <summary>
    /// Renommage, déplacement, désactivation, réactivation et coordonnées, en une fois : tout est contrôlé avant
    /// la première écriture, et une seule entrée d'historique est ajoutée (RG-004).
    /// </summary>
    public Result<UnitChangeSet> Update(UnitUpdate update, UnitTreeFacts facts, Guid? changedBy, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(update);
        ArgumentNullException.ThrowIfNull(facts);

        var moved = update.ParentId is not null && update.ParentId != ParentId;
        var active = update.Active ?? Active;
        if (moved && CheckMove(facts) is { } moveError)
        {
            return moveError;
        }

        if (moved && facts.TargetParent!.Id != update.ParentId)
        {
            return OrganizationErrors.UnitNotFound;
        }

        if (Active && !active && facts.HasActiveChildren)
        {
            return OrganizationErrors.HasActiveChildren;
        }

        var errors = new FieldErrors();
        var details = ReadDetails(update, errors);
        CheckParentActivity(moved, active, facts.TargetParent, errors);
        var validTo = EndDate(update, active, now, errors);

        var before = Snapshot();
        var after = new UnitState(details.Name, details.Acronym, moved ? facts.TargetParent!.Id : ParentId, active, validTo);
        var changes = Changes(before, after);
        var reason = errors.Optional("changeReason", update.Reason, ReasonMaxLength);
        if (changes.Count > 0 && reason is null)
        {
            errors.Add("changeReason", "Le motif est obligatoire.");
        }

        if (errors.Any)
        {
            return OrganizationErrors.Invalid(errors.ToDictionary());
        }

        var previousParentId = moved ? ParentId : null;
        var changed = changes.Count > 0
            || !string.Equals(details.City, City, StringComparison.Ordinal)
            || !string.Equals(details.Website, Website, StringComparison.Ordinal);

        (Name, Acronym, City, Website) = (details.Name, details.Acronym, details.City, details.Website);
        (ParentId, Active, ValidTo) = (after.ParentId, after.Active, after.ValidTo);
        InstitutionId = moved ? facts.TargetParent!.InstitutionId : InstitutionId;
        UpdatedAt = changed ? now : UpdatedAt;
        if (changes.Count > 0)
        {
            _history.Add(UnitHistoryEntry.Record(Id, new UnitStateChange(before, after), reason!, changedBy, now));
        }

        return new UnitChangeSet(this, changes, previousParentId, moved ? ParentId : null);
    }

    private static List<string> Changes(UnitState before, UnitState after)
    {
        List<string> changes = [];
        if (!string.Equals(before.Name, after.Name, StringComparison.Ordinal)
            || !string.Equals(before.Acronym, after.Acronym, StringComparison.Ordinal))
        {
            changes.Add(UnitChangeKinds.Name);
        }

        if (before.ParentId != after.ParentId)
        {
            changes.Add(UnitChangeKinds.Parent);
        }

        if (before.Active != after.Active)
        {
            changes.Add(UnitChangeKinds.Active);
        }

        return changes;
    }

    private Error? CheckMove(UnitTreeFacts facts)
    {
        if (IsRoot || facts.TargetIsSelfOrDescendant)
        {
            return OrganizationErrors.InvalidMove;
        }

        if (facts.TargetParent is not { } target)
        {
            return OrganizationErrors.UnitNotFound;
        }

        return UnitHierarchy.IsAllowedChild(target.Type, target.IsRoot, Type) ? null : OrganizationErrors.InvalidParentType;
    }

    // Une unité active n'a jamais de parent inactif (RG-005).
    private void CheckParentActivity(bool moved, bool active, UnitParent? parent, FieldErrors errors)
    {
        if (moved && parent is not { Active: true })
        {
            errors.Add("parentId", "L'unité parente est désactivée.");
        }

        if (!Active && active && !IsRoot && parent is not { Active: true })
        {
            errors.Add("active", "La réactivation exige une unité parente active.");
        }
    }

    private (string Name, string? Acronym, string? City, string? Website) ReadDetails(UnitUpdate update, FieldErrors errors)
    {
        var name = update.Name is null ? Name : errors.Required("name", update.Name, NameMaxLength);
        var acronym = Acronym;
        if (update.Acronym is not null)
        {
            acronym = IsRoot
                ? errors.Required("acronym", update.Acronym, AcronymMaxLength)
                : errors.Optional("acronym", update.Acronym, AcronymMaxLength);
        }

        if (!IsRoot && update.City is not null)
        {
            errors.Add("city", "Réservé à un établissement.");
        }

        if (!IsRoot && update.Website is not null)
        {
            errors.Add("website", "Réservé à un établissement.");
        }

        var city = update.City is null ? City : errors.Optional("city", update.City, CityMaxLength);
        var website = update.Website is null ? Website : errors.Optional("website", update.Website, WebsiteMaxLength);
        return (name, acronym, city, website);
    }

    private DateOnly? EndDate(UnitUpdate update, bool active, DateTimeOffset now, FieldErrors errors)
    {
        var deactivation = Active && !active;
        if (update.ValidTo is not null && !deactivation)
        {
            errors.Add("validTo", "La date de fin n'est admise qu'avec une désactivation.");
        }
        else if (update.ValidTo < ValidFrom)
        {
            errors.Add("validTo", "La date de fin précède la date de début.");
        }

        if (Active == active)
        {
            return ValidTo;
        }

        if (active)
        {
            return null;
        }

        // Sans date fournie, la fin ne précède jamais un début encore à venir.
        var today = DateOf(now);
        return update.ValidTo ?? (today > ValidFrom ? today : ValidFrom);
    }

    private static DateOnly DateOf(DateTimeOffset instant) => DateOnly.FromDateTime(instant.UtcDateTime);

    private UnitState Snapshot() => new(Name, Acronym, ParentId, Active, ValidTo);
}
