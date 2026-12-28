using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;
using Pnmt.Infrastructure.Common.Http;
using Pnmt.Organization.Application;

namespace Pnmt.Organization.Endpoints;

internal static class OrganizationResultEndpoints
{
    /// <summary>200 avec l'ETag de la version renvoyée.</summary>
    public static IResult OkWithETag<T>(this HttpResponse response, Versioned<T> versioned)
    {
        response.Headers[HeaderNames.ETag] = ETag.Format(versioned.Version);
        return Results.Ok(versioned.Value);
    }

    public static IResult Created<T>(T value, string? location = null) =>
        location is null
            ? Results.Json(value, statusCode: StatusCodes.Status201Created)
            : Results.Created(location, value);
}
