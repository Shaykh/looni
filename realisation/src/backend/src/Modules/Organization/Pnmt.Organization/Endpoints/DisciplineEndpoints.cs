using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Http;
using Pnmt.Infrastructure.Common.Persistence;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.Organization.Application.Disciplines;
using Pnmt.Organization.Infrastructure;
using Pnmt.SharedKernel;
using Wolverine;

namespace Pnmt.Organization.Endpoints;

/// <summary>Référentiel national des disciplines (US-016).</summary>
public static class DisciplineEndpoints
{
    private const string Route = "/api/backoffice/v1/disciplines";
    private const string PublicRoute = "/api/public/v1/disciplines";
    private const string Tag = "Referentiel";

    public static void Map(IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapGet(PublicRoute, ListAsync)
            .WithName("listDisciplines")
            .WithTags(Tag)
            .AllowAnonymous()
            .WithMetadata(new PublicPolicyMetadata(Policies.Pol003))
            .Produces<DisciplineDto[]>();

        app.MapPost(Route, CreateAsync)
            .WithName("createDiscipline")
            .WithTags(Tag)
            .RequireAuthorization(Policies.Pol006)
            .Audits<CreateDisciplineCommand>()
            .Produces<DisciplineDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        app.MapPatch(Route + "/{disciplineId:guid}", UpdateAsync)
            .WithName("updateDiscipline")
            .WithTags(Tag)
            .RequireAuthorization(Policies.Pol006)
            .Audits<UpdateDisciplineCommand>("discipline", "disciplineId")
            .Produces<DisciplineDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);
    }

    // Les écrans d'administration, authentifiés, voient aussi les inactives (champ « active »).
    private static async Task<IResult> ListAsync(HttpContext context, IMessageBus bus, CancellationToken ct)
    {
        var activeOnly = context.User.Identity?.IsAuthenticated != true;
        var result = await bus.InvokeAsync<Result<DisciplineDto[]>>(new ListDisciplinesQuery(activeOnly), ct).ConfigureAwait(false);
        return result.ToHttpResult(disciplines => Results.Ok(disciplines));
    }

    private static async Task<IResult> CreateAsync(DisciplineInput body, IMessageBus bus, CancellationToken ct)
    {
        var command = new CreateDisciplineCommand(body.ParentId, body.Code, body.Label, body.Active);
        var result = await UniqueViolation.GuardAsync(
            () => bus.InvokeAsync<Result<DisciplineDto>>(command, ct), OrganizationConstraints.Errors).ConfigureAwait(false);
        return result.ToHttpResult(discipline => OrganizationResultEndpoints.Created(discipline));
    }

    private static async Task<IResult> UpdateAsync(
        Guid disciplineId, DisciplineInput body, IMessageBus bus, CancellationToken ct)
    {
        var command = new UpdateDisciplineCommand(
            disciplineId, body.ParentIdProvided, body.ParentId, body.Code, body.Label, body.Active);
        var result = await UniqueViolation.GuardAsync(
            () => bus.InvokeAsync<Result<DisciplineDto>>(command, ct), OrganizationConstraints.Errors).ConfigureAwait(false);
        return result.ToHttpResult(discipline => Results.Ok(discipline));
    }

    /// <summary>Schéma <c>DisciplineInput</c> : distingue <c>parentId</c> absent de <c>parentId</c> nul.</summary>
    public sealed class DisciplineInput
    {
        private readonly Guid? _parentId;

        public Guid? ParentId
        {
            get => _parentId;
            init
            {
                _parentId = value;
                ParentIdProvided = true;
            }
        }

        public string? Code { get; init; }

        public string? Label { get; init; }

        public bool? Active { get; init; }

        internal bool ParentIdProvided { get; private init; }
    }
}
