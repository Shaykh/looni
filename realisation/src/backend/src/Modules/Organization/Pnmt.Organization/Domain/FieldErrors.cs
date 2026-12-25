namespace Pnmt.Organization.Domain;

/// <summary>Accumule les erreurs de validation d'un agrégat, champ par champ.</summary>
internal sealed class FieldErrors
{
    private readonly Dictionary<string, List<string>> _errors = new(StringComparer.Ordinal);

    public bool Any => _errors.Count > 0;

    public void Add(string field, string message)
    {
        if (!_errors.TryGetValue(field, out var messages))
        {
            _errors[field] = messages = [];
        }

        messages.Add(message);
    }

    /// <summary>Texte obligatoire, sans espaces de bord.</summary>
    public string Required(string field, string? value, int maxLength)
    {
        var text = value?.Trim() ?? string.Empty;
        if (text.Length == 0)
        {
            Add(field, "Valeur obligatoire.");
        }

        CheckLength(field, text, maxLength);
        return text;
    }

    /// <summary>Texte facultatif : vide équivaut à absent.</summary>
    public string? Optional(string field, string? value, int maxLength)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        CheckLength(field, text, maxLength);
        return text;
    }

    public IReadOnlyDictionary<string, string[]> ToDictionary() =>
        _errors.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray(), StringComparer.Ordinal);

    private void CheckLength(string field, string text, int maxLength)
    {
        if (text.Length > maxLength)
        {
            Add(field, $"{maxLength} caractères au plus.");
        }
    }
}
