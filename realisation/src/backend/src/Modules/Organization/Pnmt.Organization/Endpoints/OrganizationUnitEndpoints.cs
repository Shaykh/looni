using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Net.Http.Headers;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Http;
using Pnmt.Infrastructure.Common.Persistence;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.Organization.Application;
using Pnmt.Organization.Application.Units;
using Pnmt.Organization.Domain.Units;
using Pnmt.Organization.Infrastructure;
using Pnmt.SharedKernel;
using Wolverine;

namespace Pnmt.Organization.Endpoints;

/// <summary>Établissements et unités (US-001 à US-004).</summary>
public static class OrganizationUnitEndpoints
{
    private const string Route = "/api/backoffice/v1/organizations";
    private const string PublicRoute = "/api/public/v1/organizations";
    private const string Tag = "Referentiel";
    private const string UnitKey = "unitId";

    public static void Map(IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        MapReads(app);
        MapWrites(app);
    }

    private static void MapReads(IEndpointRouteBuilder app)
    {
        app.MapGet(PublicRoute, (Guid? parentId, bool? rootsOnly, string? type, IMessageBus bus, CancellationToken ct) =>
                ListAsync(bus, parentId, rootsOnly ?? false, type, includeInactive: false, search: null, ct))
            .WithName("listPublicOrganizations")
            .WithTags(Tag)
            .AllowAnonymous()
            .WithMetadata(new PublicPolicyMetadata(Policies.Pol003))
            .Produces<OrganizationUnitDto[]>()
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        app.MapGet(Route, (
                Guid? parentId, bool? rootsOnly, string? type, bool? includeInactive, string? q, IMessageBus bus, CancellationToken ct) =>
                ListAsync(bus, parentId, rootsOnly ?? false, type, includeInactive ?? false, q, ct))
            .WithName("listOrganizationUnits")
            .WithTags(Tag)
            .RequireAuthorization(Policies.Pol003)
            .Produces<OrganizationUnitDto[]>()
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        app.MapGet(Route + "/{unitId:guid}", GetAsync)
            .WithName("getOrganizationUnit")
            .WithTags(Tag)
            .RequireAuthorization(Policies.Pol003)
            .Produces<OrganizationUnitDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet(Route + "/{unitId:guid}/history", HistoryAsync)
            .WithName("getOrganizationUnitHistory")
            .WithTags(Tag)
            .RequireAuthorization(Policies.Pol002)
            .Produces<HistoryEntryDto[]>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static void MapWrites(IEndpointRouteBuilder app)
    {
        app.MapPost(Route, CreateInstitutionAsync)
            .WithName("createInstitution")
            .WithTags(Tag)
            .RequireAuthorization(Policies.Pol001)
            .Audits<CreateInstitutionCommand>()
            .Produces<OrganizationUnitDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        app.MapPatch(Route + "/{unitId:guid}", UpdateAsync)
            .WithName("updateOrganizationUnit")
            .WithTags(Tag)
            .RequireAuthorization(Policies.Pol002)
            .Audits<UpdateOrganizationUnitCommand>(UnitAudit.Resource, UnitKey)
            .Produces<OrganizationUnitDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status412PreconditionFailed)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status428PreconditionRequired);

        app.MapPost(Route + "/{unitId:guid}/children", CreateUnitAsync)
            .WithName("createOrganizationUnit")
            .WithTags(Tag)
            .RequireAuthorization(Policies.Pol002)
            .Audits<CreateOrganizationUnitCommand>(UnitAudit.Resource, UnitKey)
            .Produces<OrganizationUnitDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);
    }

    private static async Task<IResult> ListAsync(
        IMessageBus bus, Guid? parentId, bool rootsOnly, string? type, bool includeInactive, string? search, CancellationToken ct)
    {
        var result = await bus.InvokeAsync<Result<OrganizationUnitDto[]>>(
            new ListOrganizationUnitsQuery(parentId, rootsOnly, ParseType(type), includeInactive, search), ct).ConfigureAwait(false);
        return result.ToHttpResult(units => Results.Ok(units));
    }

    // Valeur hors de l'énumération du contrat : requête invalide, comme un paramètre illisible.
    private static UnitType? ParseType(string? code)
    {
        if (string.IsNullOrEmpty(code))
        {
            return null;
        }

        foreach (var type in Enum.GetValues<UnitType>())
        {
            if (string.Equals(type.ToCode(), code, StringComparison.Ordinal))
            {
                return type;
            }
        }

        throw new BadHttpRequestException("Unknown unit type.");
    }

    private static async Task<IResult> CreateInstitutionAsync(InstitutionInput body, IMessageBus bus, CancellationToken ct)
    {
        var command = new CreateInstitutionCommand(
            body.Name, body.Acronym, body.Type, body.Sector, body.City, body.Website, body.EmailDomains);
        var result = await UniqueViolation.GuardAsync(
            () => bus.InvokeAsync<Result<OrganizationUnitDto>>(command, ct), OrganizationConstraints.Errors).ConfigureAwait(false);
        return result.ToHttpResult(unit => OrganizationResultEndpoints.Created(unit, $"{Route}/{unit.Id}"));
    }

    private static async Task<IResult> GetAsync(Guid unitId, HttpResponse response, IMessageBus bus, CancellationToken ct)
    {
        var result = await bus.InvokeAsync<Result<Versioned<OrganizationUnitDto>>>(
            new GetOrganizationUnitQuery(unitId), ct).ConfigureAwait(false);
        return result.ToHttpResult(response.OkWithETag);
    }

    private static async Task<IResult> UpdateAsync(
        Guid unitId,
        OrganizationUnitUpdate body,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        HttpResponse response,
        IMessageBus bus,
        CancellationToken ct)
    {
        var command = new UpdateOrganizationUnitCommand(
            unitId, ifMatch, body.Name, body.Acronym, body.ParentId, body.Active, body.ValidTo, body.City, body.Website,
            body.ChangeReason);
        var result = await UniqueViolation.GuardAsync(
            () => bus.InvokeAsync<Result<Versioned<OrganizationUnitDto>>>(command, ct),
            OrganizationConstraints.Errors).ConfigureAwait(false);
        return result.ToHttpResult(response.OkWithETag);
    }

    private static async Task<IResult> CreateUnitAsync(
        Guid unitId, OrganizationUnitInput body, IMessageBus bus, CancellationToken ct)
    {
        var command = new CreateOrganizationUnitCommand(unitId, body.Type, body.Name, body.Acronym, body.ValidFrom);
        var result = await UniqueViolation.GuardAsync(
            () => bus.InvokeAsync<Result<OrganizationUnitDto>>(command, ct), OrganizationConstraints.Errors).ConfigureAwait(false);
        return result.ToHttpResult(unit => OrganizationResultEndpoints.Created(unit));
    }

    private static async Task<IResult> HistoryAsync(Guid unitId, IMessageBus bus, CancellationToken ct)
    {
        var result = await bus.InvokeAsync<Result<HistoryEntryDto[]>>(
            new GetOrganizationUnitHistoryQuery(unitId), ct).ConfigureAwait(false);
        return result.ToHttpResult(entries => Results.Ok(entries));
    }

    public sealed record InstitutionInput(
        string? Name,
        string? Acronym,
        string? Type,
        string? Sector,
        string? City,
        string? Website,
        IReadOnlyList<string>? EmailDomains);

    public sealed record OrganizationUnitInput(string? Type, string? Name, string? Acronym, DateOnly? ValidFrom);

    public sealed record OrganizationUnitUpdate(
        string? Name,
        string? Acronym,
        Guid? ParentId,
        bool? Active,
        DateOnly? ValidTo,
        string? City,
        string? Website,
        string? ChangeReason);
}
