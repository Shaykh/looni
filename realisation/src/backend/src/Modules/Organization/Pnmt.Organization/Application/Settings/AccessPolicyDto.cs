using System.Text.Json;
using System.Text.Json.Serialization;

namespace Pnmt.Organization.Application.Settings;

/// <summary>Schéma <c>AccessPolicyInput</c> du contrat ; <c>embargo</c> n'est admis qu'absent ou nul (H7).</summary>
public sealed record AccessPolicyDto(
    string? ViewLevel,
    string? DownloadLevel,
    string? RecordVisibility,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? LicenseCode,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] JsonElement? Embargo = null);
