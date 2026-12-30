using System.Text.Json;
using FluentValidation;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Domain;
using Pnmt.Access.Domain.Users;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;

namespace Pnmt.Access.Application.Profile;

/// <summary>Forme enregistrée des préférences (<c>jsonb</c>).</summary>
public static class NotificationPreferencesJson
{
    public static NotificationPreferences Read(string? json) => json is null
        ? NotificationPreferences.Default
        : JsonSerializer.Deserialize<NotificationPreferences>(json, JsonSerializerOptions.Web)!;

    public static string Write(NotificationPreferences preferences) =>
        JsonSerializer.Serialize(preferences, JsonSerializerOptions.Web);
}
