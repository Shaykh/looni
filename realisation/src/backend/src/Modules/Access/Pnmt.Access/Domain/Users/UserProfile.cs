using Pnmt.SharedKernel;

namespace Pnmt.Access.Domain.Users;

/// <summary>Compte (DAT §8.2) ; <c>ExternalId</c> est le <c>sub</c> Keycloak. Jamais supprimé par une requête.</summary>
public sealed class UserProfile : AggregateRoot<Guid>
{
    public const int ExternalIdMaxLength = 255;
    public const int DisplayNameMaxLength = 200;
    public const int ProviderCompanyMaxLength = 200;

    private UserProfile(Guid id)
        : base(id)
    {
    }

    public string ExternalId { get; private set; } = string.Empty;

    /// <summary>Unique sans tenir compte de la casse.</summary>
    public string Email { get; private set; } = string.Empty;

    public string DisplayName { get; private set; } = string.Empty;

    public UserStatus Status { get; private set; }

    public string? ProviderCompany { get; private set; }

    /// <summary>Le compte n'ouvre plus aucun droit à partir de ce jour (RG-023).</summary>
    public DateOnly? AccountEndDate { get; private set; }

    /// <summary>
    /// Jour du retrait de la date de fin qui a mis fin à la qualité de prestataire (RG-023) : une affectation
    /// terminée avant ce jour ne fait plus du compte un prestataire.
    /// </summary>
    public DateOnly? ProviderEndedOn { get; private set; }

    /// <summary>
    /// Date de fin fixée par un <c>national-admin</c> : un administrateur d'établissement ne la dépasse pas (RG-018).
    /// Absente : aucun plafond.
    /// </summary>
    public DateOnly? NationalEndDateCeiling { get; private set; }

    public DateTimeOffset? LastLoginAt { get; private set; }

    /// <summary>Première connexion avec second facteur ; RG-027 ne compte que les comptes qui en ont une.</summary>
    public DateTimeOffset? MfaLoginAt { get; private set; }

    /// <summary>
    /// Vrai si l'arrêt du compte a été décidé par un administrateur d'établissement, qui peut alors le lever
    /// (RG-018). Faux par défaut : décision nationale, changement automatique ou origine inconnue.
    /// </summary>
    public bool StatusLiftableByInstitution { get; private set; }

    /// <summary>Préférences de courriel et de notification (<c>jsonb</c>), absentes par défaut.</summary>
    public string? NotificationPrefs { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Jeton de concurrence (ETag).</summary>
    public uint Version { get; private set; }

    public static UserProfile Create(string externalId, string email, string displayName, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(externalId);
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);

        var name = displayName.Trim();
        return new UserProfile(Guid.CreateVersion7())
        {
            ExternalId = externalId,
            Email = email.Trim(),
            DisplayName = name[..Math.Min(name.Length, DisplayNameMaxLength)],
            Status = UserStatus.Active,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    public void Rename(string displayName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        DisplayName = displayName.Trim();
    }

    public void ChangeStatus(UserStatus status, bool liftableByInstitution = false)
    {
        Status = status;
        StatusLiftableByInstitution = liftableByInstitution;
    }

    public void SetNotificationPreferences(string preferences) => NotificationPrefs = preferences;

    public void SetProviderCompany(string? providerCompany) =>
        ProviderCompany = string.IsNullOrWhiteSpace(providerCompany) ? null : providerCompany.Trim();

    public void SetAccountEndDate(DateOnly? accountEndDate) => AccountEndDate = accountEndDate;

    public void EndProviderStatus(DateOnly day) => ProviderEndedOn = day;

    public void SetNationalEndDateCeiling(DateOnly? ceiling) => NationalEndDateCeiling = ceiling;

    /// <summary>Change la version (ETag) même quand seules des valeurs identiques sont reçues.</summary>
    public void Touch(DateTimeOffset now) => UpdatedAt = now;

    /// <summary>Le compte ouvre des droits ce jour-là : actif et non échu (RG-023).</summary>
    public bool IsUsableOn(DateOnly today) =>
        Status == UserStatus.Active && (AccountEndDate is not { } end || end > today);
}
