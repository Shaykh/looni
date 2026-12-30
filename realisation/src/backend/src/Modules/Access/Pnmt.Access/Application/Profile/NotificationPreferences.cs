using Pnmt.Access.Application.Affiliations;
using Pnmt.Access.Application.Users;

namespace Pnmt.Access.Application.Profile;

/// <summary>Préférences facultatives (RG-252) ; les notifications obligatoires n'en dépendent pas.</summary>
public sealed record NotificationPreferences(bool Email, bool InApp)
{
    public static NotificationPreferences Default { get; } = new(Email: true, InApp: true);
}
