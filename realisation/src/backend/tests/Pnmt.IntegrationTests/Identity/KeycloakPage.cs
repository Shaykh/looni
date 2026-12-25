using System.Net;
using System.Text.RegularExpressions;

namespace Pnmt.IntegrationTests.Identity;

/// <summary>Page affichée par Keycloak, ou retour vers l'application (<see cref="Callback"/>).</summary>
internal sealed record KeycloakPage(HttpStatusCode Status, string Html, Uri Address, Uri? Callback)
{
    public bool HasForm(string id) => FormAction(id) is not null;

    public Uri? FormAction(string id)
    {
        var tag = Regex.Match(Html, $"""<form\b[^>]*\bid="{Regex.Escape(id)}"[^>]*>""", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1));
        return tag.Success ? Attribute(tag.Value, "action") : null;
    }

    public string Input(string name)
    {
        var tag = Regex.Match(Html, $"""<input\b[^>]*\bname="{Regex.Escape(name)}"[^>]*>""", RegexOptions.None, TimeSpan.FromSeconds(1));
        var value = Regex.Match(tag.Value, "\\bvalue=\"(?<value>[^\"]*)\"", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1));
        return value.Success
            ? WebUtility.HtmlDecode(value.Groups["value"].Value)
            : throw new InvalidOperationException($"Input '{name}' not found: {Text}");
    }

    public bool HasInput(string name) => Html.Contains($"name=\"{name}\"", StringComparison.Ordinal);

    public Uri Link(string pathFragment)
    {
        var tag = Regex.Match(Html, $"""<a\b[^>]*\bhref="(?<href>[^"]*{Regex.Escape(pathFragment)}[^"]*)"[^>]*>""", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1));
        return tag.Success
            ? new Uri(Address, WebUtility.HtmlDecode(tag.Groups["href"].Value))
            : throw new InvalidOperationException($"Link '{pathFragment}' not found: {Text}");
    }

    /// <summary>Texte visible, sans balises ni scripts.</summary>
    public string Text
    {
        get
        {
            var body = Regex.Replace(Html, "<(?<tag>script|style|head)\\b.*?</\\k<tag>>", " ", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1));
            var text = WebUtility.HtmlDecode(Regex.Replace(body, "<[^>]+>", " ", RegexOptions.None, TimeSpan.FromSeconds(1)));
            return Regex.Replace(text, "\\s+", " ", RegexOptions.None, TimeSpan.FromSeconds(1)).Trim();
        }
    }

    private Uri? Attribute(string tag, string name)
    {
        var value = Regex.Match(tag, $"\\b{name}=\"(?<value>[^\"]*)\"", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1));
        return value.Success ? new Uri(Address, WebUtility.HtmlDecode(value.Groups["value"].Value)) : null;
    }
}
