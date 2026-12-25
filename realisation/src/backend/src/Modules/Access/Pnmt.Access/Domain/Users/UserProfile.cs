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

    public DateTimeOffset? LastLoginAt { get; private set; }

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
}
