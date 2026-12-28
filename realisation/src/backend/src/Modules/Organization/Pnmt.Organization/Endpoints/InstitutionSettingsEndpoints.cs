using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Http;
using Pnmt.Infrastructure.Common.Persistence;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.Organization.Application;
using Pnmt.Organization.Application.Settings;
using Pnmt.Organization.Infrastructure;
using Pnmt.SharedKernel;
using Wolverine;

namespace Pnmt.Organization.Endpoints;

/// <summary>Paramétrage d'un établissement (US-005).</summary>
public static class InstitutionSettingsEndpoints
{
    private const string Route = "/api/backoffice/v1/organizations/{unitId:guid}/settings";
    private const string Tag = "Referentiel";

    public static void Map(IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapGet(Route, GetAsync)
            .WithName("getInstitutionSettings")
            .WithTags(Tag)
            .RequireAuthorization(Policies.Pol008)
            .Produces<InstitutionSettingsDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapPut(Route, UpdateAsync)
            .WithName("updateInstitutionSettings")
            .WithTags(Tag)
            .RequireAuthorization(Policies.Pol008)
            .Audits<UpdateInstitutionSettingsCommand>("institution-settings", "unitId")
            .Produces<InstitutionSettingsDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status428PreconditionRequired);
    }

    private static async Task<IResult> GetAsync(Guid unitId, HttpResponse response, IMessageBus bus, CancellationToken ct)
    {
        var result = await bus.InvokeAsync<Result<Versioned<InstitutionSettingsDto>>>(
            new GetInstitutionSettingsQuery(unitId), ct).ConfigureAwait(false);
        return result.ToHttpResult(response.OkWithETag);
    }

    private static async Task<IResult> UpdateAsync(
        Guid unitId,
        InstitutionSettingsInput body,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        HttpResponse response,
        IMessageBus bus,
        CancellationToken ct)
    {
        var command = new UpdateInstitutionSettingsCommand(
            unitId, ifMatch, body.ValidationLevels, body.DefaultAccessPolicy, body.EmailDomains, body.AdditionalRequiredFields);
        var result = await UniqueViolation.GuardAsync(
            () => bus.InvokeAsync<Result<Versioned<InstitutionSettingsDto>>>(command, ct),
            OrganizationConstraints.Errors).ConfigureAwait(false);
        return result.ToHttpResult(response.OkWithETag);
    }

    public sealed record InstitutionSettingsInput(
        IReadOnlyList<ValidationLevelDto>? ValidationLevels,
        AccessPolicyDto? DefaultAccessPolicy,
        IReadOnlyList<string>? EmailDomains,
        IReadOnlyList<string>? AdditionalRequiredFields);
}
