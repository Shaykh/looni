using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.Net.Http.Headers;
using Pnmt.SharedKernel;

namespace Pnmt.Infrastructure.Common.Http;

/// <summary>
/// Refuse le caractère U+0000, que PostgreSQL n'admet dans aucun texte, et toute chaîne indécodable : dans un corps
/// JSON (à toute profondeur, noms de propriétés compris) et dans les paramètres de requête. 422
/// <c>validation.failed</c> si l'opération le déclare, sinon 400 <c>request.invalid</c>. Un jeu de caractères non
/// pris en charge : 415. La valeur n'est ni renvoyée ni journalisée.
/// </summary>
public static class InputGuard
{
    private const char Forbidden = '\0';
    private const string Message = "Caractère non admis.";
    private const string Body = "body";

    /// <summary>À placer après l'autorisation : un appel refusé reste un 401 ou un 403.</summary>
    public static IApplicationBuilder UsePnmtInputGuard(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        // Un type de contenu que l'opération n'accepte pas est refusé par le routage, avant la liaison et sans corps.
        app.UseStatusCodePages(context => context.HttpContext.Response.StatusCode == StatusCodes.Status415UnsupportedMediaType
            ? RefuseMediaTypeAsync(context.HttpContext)
            : Task.CompletedTask);

        return app.Use(async (context, next) =>
        {
            if (context.GetEndpoint() is not null && !HasSupportedCharset(context.Request))
            {
                await RefuseMediaTypeAsync(context).ConfigureAwait(false);
                return;
            }

            var field = context.GetEndpoint() is null ? null : await FindAsync(context.Request).ConfigureAwait(false);
            if (field is null)
            {
                await next(context).ConfigureAwait(false);
                return;
            }

            await RefuseAsync(context, field).ConfigureAwait(false);
        });
    }

    // La liaison du corps et l'examen ci-dessous lèveraient sur un jeu de caractères inconnu.
    private static bool HasSupportedCharset(HttpRequest request)
    {
        if (!request.HasJsonContentType()
            || !MediaTypeHeaderValue.TryParse(request.ContentType, out var type)
            || !type.Charset.HasValue)
        {
            return true;
        }

        try
        {
            _ = Encoding.GetEncoding(HeaderUtilities.RemoveQuotes(type.Charset).ToString());
            return true;
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    private static Task RefuseMediaTypeAsync(HttpContext context) =>
        TypedResults.Problem(ProblemDetailsMapping.Create(
            ErrorCodes.RequestInvalid,
            "Requête invalide.",
            StatusCodes.Status415UnsupportedMediaType,
            context.TraceIdentifier)).ExecuteAsync(context);

    private static async Task<string?> FindAsync(HttpRequest request)
    {
        foreach (var (name, values) in request.Query)
        {
            if (name.Contains(Forbidden, StringComparison.Ordinal)
                || values.Any(value => value?.Contains(Forbidden, StringComparison.Ordinal) == true))
            {
                return name.Replace("\0", string.Empty, StringComparison.Ordinal);
            }
        }

        return request.HasJsonContentType() ? await FindInBodyAsync(request).ConfigureAwait(false) : null;
    }

    private static async Task<string?> FindInBodyAsync(HttpRequest request)
    {
        request.EnableBuffering();
        try
        {
            // Même jeu de caractères que la liaison du corps, qui accepte autre chose qu'UTF-8.
            var encoding = MediaTypeHeaderValue.Parse(request.ContentType).Encoding ?? Encoding.UTF8;
            var content = encoding.CodePage == Encoding.UTF8.CodePage
                ? request.Body
                : Encoding.CreateTranscodingStream(request.Body, encoding, Encoding.UTF8, leaveOpen: true);
            using var document = await JsonDocument
                .ParseAsync(content, cancellationToken: request.HttpContext.RequestAborted).ConfigureAwait(false);
            return Find(document.RootElement, string.Empty);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or ArgumentException)
        {
            return null; // Corps illisible : la liaison le refuse ensuite.
        }
        finally
        {
            request.Body.Position = 0;
        }
    }

    /// <returns>Chemin du premier champ en cause, noté comme ceux des validateurs ; <c>null</c> sinon.</returns>
    private static string? Find(JsonElement element, string path)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                return Decode(element.GetString) is { } text && !text.Contains(Forbidden, StringComparison.Ordinal)
                    ? null
                    : Named(path);
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    if (Decode(() => property.Name) is not { } name || name.Contains(Forbidden, StringComparison.Ordinal))
                    {
                        return Named(path);
                    }

                    var child = path.Length == 0 ? name : $"{path}.{name}";
                    if (Find(property.Value, child) is { } found)
                    {
                        return found;
                    }
                }

                return null;
            case JsonValueKind.Array:
                var index = 0;
                foreach (var item in element.EnumerateArray())
                {
                    if (Find(item, $"{path}[{index++}]") is { } found)
                    {
                        return found;
                    }
                }

                return null;
            default:
                return null;
        }
    }

    /// <returns><c>null</c> pour une chaîne indécodable, comme un caractère de substitution isolé.</returns>
    private static string? Decode(Func<string?> read)
    {
        try
        {
            return read();
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static string Named(string path) => path.Length == 0 ? Body : path;

    private static Task RefuseAsync(HttpContext context, string field)
    {
        var declared = context.GetEndpoint()!.Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>()
            .Any(response => response.StatusCode == StatusCodes.Status422UnprocessableEntity);
        var problem = declared
            ? ProblemDetailsMapping.ToProblemDetails(
                new Error(
                    ErrorCodes.ValidationFailed,
                    "Données invalides.",
                    ErrorCategory.Validation,
                    new Dictionary<string, string[]>(StringComparer.Ordinal) { [field] = [Message] }),
                context.TraceIdentifier)
            : ProblemDetailsMapping.Create(
                ErrorCodes.RequestInvalid, "Requête invalide.", StatusCodes.Status400BadRequest, context.TraceIdentifier);

        return TypedResults.Problem(problem).ExecuteAsync(context);
    }
}
