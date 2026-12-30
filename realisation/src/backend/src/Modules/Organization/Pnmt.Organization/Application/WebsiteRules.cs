namespace Pnmt.Organization.Application;

internal static class WebsiteRules
{
    public const string Message = "Adresse http ou https complète attendue.";

    /// <summary>Vide admis (absent, ou effacement) ; sinon adresse absolue en http ou https.</summary>
    public static bool IsValid(string? value)
    {
        var text = value?.Trim();
        return string.IsNullOrEmpty(text)
            || (Uri.TryCreate(text, UriKind.Absolute, out var uri)
                && (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal)
                    || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)));
    }
}
