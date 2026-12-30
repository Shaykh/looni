using System.Text.Json;
using Pnmt.Access.Domain.Affiliations;

namespace Pnmt.Access.Application.Affiliations;

/// <summary>Codes du contrat et du catalogue des affiliations.</summary>
public static class AffiliationCodes
{
    public const string Granted = "granted";
    public const string Updated = "updated";
    public const string Revoked = "revoked";
    public const string Expired = "expired";

    public const string EmailDomain = "email_domain";
    public const string Manual = "manual";

    public const string Approve = "approve";
    public const string Reject = "reject";

    public const string Pending = "pending";

    public static IReadOnlyList<string> Statuses { get; } = [.. Enum.GetValues<AffiliationStatus>().Select(Of)];

    public static string Of<TEnum>(TEnum value)
        where TEnum : struct, Enum => JsonNamingPolicy.SnakeCaseLower.ConvertName(value.ToString());

    /// <summary>Statut d'un code déjà validé.</summary>
    public static AffiliationStatus ToStatus(string code) => Enum.Parse<AffiliationStatus>(code, ignoreCase: true);
}
