using Pnmt.SharedKernel;

namespace Pnmt.Organization.Domain.Settings;

/// <summary>Paramétrage d'un établissement (RG-006, RG-007), identifié par l'établissement.</summary>
public sealed class InstitutionSettings : AggregateRoot<Guid>
{
    public const int FieldNameMaxLength = 100;

    private readonly List<EmailDomain> _emailDomains = [];

    private InstitutionSettings(Guid id)
        : base(id)
    {
    }

    public IReadOnlyList<ValidationLevel> ValidationLevels { get; private set; } = [];

    public DefaultAccessPolicy DefaultAccessPolicy { get; private set; } = null!;

    public IReadOnlyList<string> AdditionalRequiredFields { get; private set; } = [];

    /// <summary>À charger (<c>Include</c>) avant de remplacer le paramétrage.</summary>
    public IReadOnlyCollection<EmailDomain> EmailDomains => _emailDomains;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Jeton de concurrence (ETag).</summary>
    public uint Version { get; private set; }

    /// <summary>
    /// Paramétrage d'un nouvel établissement (Sécurité §4) : un niveau <c>validator</c>, consultation et
    /// téléchargement <c>authenticated</c>, fiche publique.
    /// </summary>
    public static Result<InstitutionSettings> CreateDefault(
        Guid institutionId, IReadOnlyList<string> emailDomains, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(emailDomains);

        var settings = new InstitutionSettings(institutionId) { CreatedAt = now };
        var result = settings.Replace(
            new SettingsDefinition(
                [new ValidationLevel(1, ValidationLevelKind.Validator)],
                new DefaultAccessPolicy(AccessLevel.Authenticated, AccessLevel.Authenticated, RecordVisibility.Public),
                emailDomains,
                []),
            institutionUnitIds: new HashSet<Guid>(),
            now);

        return result.IsFailure ? result.Error : settings;
    }

    /// <param name="definition">Nouveau paramétrage complet.</param>
    /// <param name="institutionUnitIds">Unités de l'établissement, pour contrôler <c>unitId</c> des niveaux.</param>
    /// <param name="now">Instant de la modification.</param>
    public Result Replace(SettingsDefinition definition, IReadOnlySet<Guid> institutionUnitIds, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(institutionUnitIds);

        var errors = new FieldErrors();
        var levels = CheckLevels(definition.ValidationLevels, institutionUnitIds, errors);
        CheckPolicy(definition, errors);
        var domains = CheckDomains(definition.EmailDomains, errors);
        var fields = definition.AdditionalRequiredFields
            .Select(field => errors.Required("additionalRequiredFields", field, FieldNameMaxLength))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (errors.Any)
        {
            return OrganizationErrors.Invalid(errors.ToDictionary());
        }

        var policy = definition.DefaultAccessPolicy;
        if (policy.DownloadLevel < policy.ViewLevel)
        {
            return OrganizationErrors.DownloadLessRestrictive;
        }

        ValidationLevels = levels;
        DefaultAccessPolicy = policy;
        AdditionalRequiredFields = fields;
        _emailDomains.RemoveAll(existing => !domains.Contains(existing.Domain, StringComparer.Ordinal));
        _emailDomains.AddRange(domains
            .Where(domain => _emailDomains.TrueForAll(existing => !string.Equals(existing.Domain, domain, StringComparison.Ordinal)))
            .Select(domain => EmailDomain.Create(domain, Id))
            .ToArray());
        // La ligne est toujours réécrite : un changement des seuls domaines doit aussi changer l'ETag.
        UpdatedAt = now;
        return Result.Success();
    }

    private static ValidationLevel[] CheckLevels(
        IReadOnlyList<ValidationLevel> requested, IReadOnlySet<Guid> institutionUnitIds, FieldErrors errors)
    {
        const string Field = "validationLevels";
        var levels = requested.OrderBy(level => level.Order).ToArray();

        if (!levels.Select(level => level.Order).SequenceEqual(Enumerable.Range(1, levels.Length)))
        {
            errors.Add(Field, "Les niveaux sont numérotés sans trou à partir de 1.");
        }

        if (levels.Any(level => !Enum.IsDefined(level.Kind)))
        {
            errors.Add(Field, "Nature de niveau inconnue.");
        }

        if (!levels.Any(level => level.Kind == ValidationLevelKind.Validator))
        {
            errors.Add(Field, "Au moins un niveau de validation est exigé.");
        }

        var opinions = levels.Count(level => level.Kind == ValidationLevelKind.SupervisorOpinion);
        if (opinions > 1 || (opinions == 1 && levels[0].Kind != ValidationLevelKind.SupervisorOpinion))
        {
            errors.Add(Field, "Un seul avis d'encadrant, et en premier.");
        }

        if (levels.Any(level => level.UnitId is { } unitId && !institutionUnitIds.Contains(unitId)))
        {
            errors.Add(Field, "L'unité d'un niveau appartient à l'établissement.");
        }

        return levels;
    }

    private static void CheckPolicy(SettingsDefinition definition, FieldErrors errors)
    {
        var policy = definition.DefaultAccessPolicy;
        if (!Enum.IsDefined(policy.ViewLevel))
        {
            errors.Add("defaultAccessPolicy.viewLevel", "Niveau inconnu.");
        }

        if (!Enum.IsDefined(policy.DownloadLevel))
        {
            errors.Add("defaultAccessPolicy.downloadLevel", "Niveau inconnu.");
        }

        if (!Enum.IsDefined(policy.RecordVisibility))
        {
            errors.Add("defaultAccessPolicy.recordVisibility", "Visibilité inconnue.");
        }

        if (definition.HasEmbargo)
        {
            errors.Add("defaultAccessPolicy.embargo", "La diffusion par défaut ne comporte pas d'embargo.");
        }
    }

    private static string[] CheckDomains(IReadOnlyList<string> requested, FieldErrors errors)
    {
        var domains = requested.Select(EmailDomainName.Normalize).Distinct(StringComparer.Ordinal).ToArray();
        if (!domains.All(EmailDomainName.IsValid))
        {
            errors.Add("emailDomains", "Nom de domaine invalide.");
        }

        return domains;
    }
}
