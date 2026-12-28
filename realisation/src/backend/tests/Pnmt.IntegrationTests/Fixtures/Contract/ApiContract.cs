using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using YamlDotNet.RepresentationModel;

namespace Pnmt.IntegrationTests.Fixtures.Contract;

/// <summary>
/// Réponses décrites par <c>docs/api-reference/openapi.yaml</c>, et contrôle d'une réponse réelle contre le schéma de
/// son opération. Un champ que le schéma ne prévoit pas est un écart, comme un mot-clé que ce contrôle ne sait pas
/// lire : rien n'est accepté faute d'avoir été vérifié.
/// </summary>
public sealed partial class ApiContract
{
    private const string ContractPath = "docs/api-reference/openapi.yaml";
    private const string ValidationCode = "validation.failed";

    // Erreurs communes à toute opération, que le contrat ne répète pas : liaison (400, 415), jeton (401), panne (500).
    private static readonly int[] Transverse = [400, 401, 415, 500];

    private static readonly string[] Methods = ["get", "put", "post", "delete", "patch"];

    private static readonly HashSet<string> Annotations =
        new(StringComparer.Ordinal) { "description", "default", "examples", "example", "title", "summary" };

    private static readonly Lazy<ApiContract> Loaded = new(Load);

    private readonly JsonObject _document;
    private readonly IReadOnlyList<Operation> _operations;

    private ApiContract(JsonObject document)
    {
        _document = document;
        _operations =
        [
            .. from path in document["paths"]!.AsObject()
               from item in path.Value!.AsObject()
               where Methods.Contains(item.Key, StringComparer.Ordinal)
               select new Operation(
                   item.Value!["operationId"]!.GetValue<string>(),
                   item.Key,
                   path.Key.Split('/'),
                   item.Value["responses"]!.AsObject()),
        ];
    }

    public static ApiContract Instance => Loaded.Value;

    /// <returns>Écarts de la réponse ; vide si elle est conforme.</returns>
    public IReadOnlyList<string> Check(string method, string path, int status, string? contentType, byte[] body)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(body);

        var operation = Find(method, path);
        if (operation is null)
        {
            // Route inconnue : seul un succès révèle une opération absente du contrat.
            return status is >= 200 and < 300 && !string.Equals(method, "OPTIONS", StringComparison.OrdinalIgnoreCase)
                ? [$"{method} {path} -> {status}: operation absent from the contract"]
                : [];
        }

        var errors = new List<string>();
        var mediaType = contentType?.Split(';')[0].Trim();
        if (operation.Responses[status.ToString(CultureInfo.InvariantCulture)] is { } declared)
        {
            CheckDeclared(Resolve(declared.AsObject()), mediaType, body, errors);
        }
        else if (!Transverse.Contains(status))
        {
            errors.Add("status code not declared");
        }
        else
        {
            CheckBody(SchemaReference("Problem"), "application/problem+json", mediaType, body, errors);
        }

        return [.. errors.Select(error => $"{operation.Id} -> {status}: {error}")];
    }

    private void CheckDeclared(JsonObject response, string? mediaType, byte[] body, List<string> errors)
    {
        if (response["content"] is not JsonObject content)
        {
            if (body.Length > 0)
            {
                errors.Add("a body is returned where the contract declares none");
            }
        }
        else if (mediaType is null || !content.ContainsKey(mediaType))
        {
            errors.Add($"content type '{mediaType}', expected {string.Join(" or ", content.Select(entry => entry.Key))}");
        }
        else if (content[mediaType]!["schema"] is JsonObject schema)
        {
            CheckBody(schema, mediaType, mediaType, body, errors);
        }
    }

    private void CheckBody(JsonObject schema, string expected, string? mediaType, byte[] body, List<string> errors)
    {
        if (!string.Equals(expected, mediaType, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add($"content type '{mediaType}', expected {expected}");
            return;
        }

        if (!expected.EndsWith("json", StringComparison.Ordinal))
        {
            return; // Fichiers : le contenu n'est pas décrit par un schéma.
        }

        JsonElement value;
        try
        {
            using var document = JsonDocument.Parse(body);
            value = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            errors.Add("body is not valid JSON");
            return;
        }

        Validate(value, [schema], "$", errors);

        // Guide A7 : ce code désigne toujours des champs.
        if (value.ValueKind == JsonValueKind.Object
            && value.TryGetProperty("code", out var code) && code.ValueKind == JsonValueKind.String
            && code.ValueEquals(ValidationCode)
            && !(value.TryGetProperty("errors", out var fields) && fields.ValueKind == JsonValueKind.Object
                && fields.EnumerateObject().Any()))
        {
            errors.Add($"'{ValidationCode}' without 'errors'");
        }
    }

    // Les schémas composés (allOf) sont mis à plat : un champ est prévu dès qu'une des parties le décrit.
    private void Validate(JsonElement value, IReadOnlyList<JsonObject> schemas, string at, List<string> errors)
    {
        var parts = new List<JsonObject>();
        foreach (var schema in schemas)
        {
            Flatten(schema, parts);
        }

        foreach (var (keyword, rule) in parts.SelectMany(part => part))
        {
            CheckKeyword(keyword, rule!, value, at, errors);
        }

        if (value.ValueKind == JsonValueKind.Object)
        {
            ValidateProperties(value, parts, at, errors);
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            var items = parts.Select(part => part["items"]).OfType<JsonObject>().ToList();
            var index = 0;
            foreach (var item in value.EnumerateArray())
            {
                Validate(item, items, $"{at}[{index++}]", errors);
            }
        }
    }

    private void ValidateProperties(JsonElement value, List<JsonObject> parts, string at, List<string> errors)
    {
        var closed = parts.Exists(part => part.ContainsKey("properties"));
        foreach (var property in value.EnumerateObject())
        {
            var described = parts.Select(part => part["properties"]?[property.Name]).OfType<JsonObject>().ToList();
            if (described.Count == 0)
            {
                var additional = parts.Select(part => part["additionalProperties"]).OfType<JsonNode>().ToList();
                described = [.. additional.OfType<JsonObject>()];
                var open = described.Count > 0
                    || additional.Exists(node => node.GetValueKind() == JsonValueKind.True)
                    || (!closed && additional.Count == 0);
                if (!open)
                {
                    errors.Add($"{at}.{property.Name}: property not described by the contract");
                    continue;
                }
            }

            Validate(property.Value, described, $"{at}.{property.Name}", errors);
        }
    }

    private static void CheckKeyword(string keyword, JsonNode rule, JsonElement value, string at, List<string> errors)
    {
        var text = value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        double? number = value.ValueKind == JsonValueKind.Number ? value.GetDouble() : null;
        int? size = value.ValueKind == JsonValueKind.Array ? value.GetArrayLength() : null;

        var respected = keyword switch
        {
            "type" => rule is JsonArray types
                ? types.Any(type => IsOfType(value, type!.GetValue<string>()))
                : IsOfType(value, rule.GetValue<string>()),
            "required" => Missing(rule, value).Length == 0,
            "enum" => value.ValueKind == JsonValueKind.Null || rule.AsArray().Any(
                allowed => string.Equals(allowed?.ToString(), value.ToString(), StringComparison.Ordinal)),
            "format" => text is null || HasFormat(text, rule.GetValue<string>()),
            "maxLength" => text is null || text.EnumerateRunes().Count() <= rule.GetValue<double>(),
            "minLength" => text is null || text.EnumerateRunes().Count() >= rule.GetValue<double>(),
            "pattern" => text is null
                || Regex.IsMatch(text, rule.GetValue<string>(), RegexOptions.None, TimeSpan.FromSeconds(1)),
            "minimum" => number is null || number >= rule.GetValue<double>(),
            "maximum" => number is null || number <= rule.GetValue<double>(),
            "minItems" => size is null || size >= rule.GetValue<double>(),
            "maxItems" => size is null || size <= rule.GetValue<double>(),
            "properties" or "items" or "additionalProperties" or "allOf" or "$ref" => true,
            _ => Annotations.Contains(keyword) || keyword.StartsWith("x-", StringComparison.Ordinal),
        };

        if (!respected)
        {
            // La règle est citée, jamais la valeur.
            var detail = string.Equals(keyword, "required", StringComparison.Ordinal)
                ? string.Join(", ", Missing(rule, value))
                : rule.ToJsonString();
            errors.Add($"{at}: '{keyword}' not respected ({detail})");
        }
    }

    private static string[] Missing(JsonNode required, JsonElement value) => value.ValueKind == JsonValueKind.Object
        ? [.. required.AsArray().Select(name => name!.GetValue<string>()).Where(name => !value.TryGetProperty(name, out _))]
        : [];

    private static bool IsOfType(JsonElement value, string type) => type switch
    {
        "object" => value.ValueKind == JsonValueKind.Object,
        "array" => value.ValueKind == JsonValueKind.Array,
        "string" => value.ValueKind == JsonValueKind.String,
        "number" => value.ValueKind == JsonValueKind.Number,
        "integer" => value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out _),
        "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
        "null" => value.ValueKind == JsonValueKind.Null,
        _ => false,
    };

    private static bool HasFormat(string text, string format) => format switch
    {
        "uuid" => Guid.TryParseExact(text, "D", out _),
        "date" => DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
        "date-time" => DateTimeWithOffset().IsMatch(text)
            && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
        "uri" => Uri.TryCreate(text, UriKind.Absolute, out _),
        "email" => text.Contains('@', StringComparison.Ordinal),
        "binary" => true,
        _ => false,
    };

    private void Flatten(JsonObject schema, List<JsonObject> parts)
    {
        var resolved = Resolve(schema);
        parts.Add(resolved);
        foreach (var branch in resolved["allOf"]?.AsArray() ?? [])
        {
            Flatten(branch!.AsObject(), parts);
        }
    }

    private JsonObject Resolve(JsonObject node)
    {
        while (node["$ref"] is { } reference)
        {
            JsonNode target = _document;
            foreach (var segment in reference.GetValue<string>()[2..].Split('/'))
            {
                target = target[segment] ?? throw new InvalidOperationException($"Unresolved reference {reference}.");
            }

            node = target.AsObject();
        }

        return node;
    }

    private static JsonObject SchemaReference(string name) => new() { ["$ref"] = $"#/components/schemas/{name}" };

    // À nombre égal de segments, la route la plus littérale l'emporte (/users/me avant /users/{userId}).
    private Operation? Find(string method, string path)
    {
        var segments = path.TrimEnd('/').Split('/');
        return _operations
            .Where(operation => string.Equals(operation.Method, method, StringComparison.OrdinalIgnoreCase)
                && operation.Segments.Length == segments.Length
                && operation.Segments.Zip(segments).All(pair => IsParameter(pair.First)
                    ? pair.Second.Length > 0
                    : string.Equals(pair.First, pair.Second, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(operation => operation.Segments.Count(segment => !IsParameter(segment)))
            .FirstOrDefault();
    }

    private static bool IsParameter(string segment) => segment.StartsWith('{');

    private static ApiContract Load()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, ContractPath)))
        {
            directory = directory.Parent;
        }

        var root = directory?.FullName ?? throw new InvalidOperationException($"{ContractPath} not found.");
        using var reader = File.OpenText(Path.Combine(root, ContractPath));
        var yaml = new YamlStream();
        yaml.Load(reader);
        return new ApiContract(ToJson(yaml.Documents[0].RootNode)!.AsObject());
    }

    private static JsonNode? ToJson(YamlNode node) => node switch
    {
        YamlMappingNode mapping => new JsonObject(mapping.Children.Select(
            child => KeyValuePair.Create(((YamlScalarNode)child.Key).Value!, ToJson(child.Value)))),
        YamlSequenceNode sequence => new JsonArray([.. sequence.Children.Select(ToJson)]),
        YamlScalarNode scalar => ToValue(scalar),
        _ => throw new InvalidOperationException("Unsupported YAML node."),
    };

    // Un scalaire entre guillemets reste un texte : ['string', 'null'] nomme le type nul.
    private static JsonValue? ToValue(YamlScalarNode scalar)
    {
        var value = scalar.Value ?? string.Empty;
        if (scalar.Style != YamlDotNet.Core.ScalarStyle.Plain)
        {
            return JsonValue.Create(value);
        }

        return value switch
        {
            "" or "null" or "~" => null,
            "true" => JsonValue.Create(true),
            "false" => JsonValue.Create(false),
            _ => double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                ? JsonValue.Create(number)
                : JsonValue.Create(value),
        };
    }

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d+)?(Z|[+-]\d{2}:\d{2})$", RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex DateTimeWithOffset();

    private sealed record Operation(string Id, string Method, string[] Segments, JsonObject Responses);
}
