using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace Pnmt.IntegrationTests.Fixtures.Contract;

/// <summary>
/// Placé en tête des hôtes d'API des fixtures : chaque réponse sous <c>/api</c> est comparée au contrat, quel que
/// soit le client du test. Un écart fait échouer la requête, avec sa description.
/// </summary>
public sealed class ContractResponseFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(CheckAsync);
        next(app);
    };

    private static async Task CheckAsync(HttpContext context, RequestDelegate next)
    {
        if (!context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        var method = context.Request.Method;
        var path = context.Request.Path.Value!;
        var response = context.Response;
        var original = response.Body;
        using var buffer = new MemoryStream();
        response.Body = buffer;
        try
        {
            await next(context);
            await response.BodyWriter.FlushAsync();
        }
        finally
        {
            response.Body = original;
        }

        if (!context.RequestAborted.IsCancellationRequested)
        {
            var errors = ApiContract.Instance.Check(
                method, path, response.StatusCode, response.ContentType, buffer.ToArray());
            if (errors.Count > 0)
            {
                throw new ContractViolationException(string.Join(Environment.NewLine, errors));
            }
        }

        if (buffer.Length > 0)
        {
            buffer.Position = 0;
            await buffer.CopyToAsync(original, context.RequestAborted);
        }
    }
}
