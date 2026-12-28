using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Pnmt.Access.Application.Affiliations;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Infrastructure;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Http;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;
using Wolverine;

namespace Pnmt.Access.Endpoints;

public static class AffiliationEndpoints
{
    /// <summary>Corps de <c>decideAffiliationRequest</c>.</summary>
    public sealed record DecisionInput(string? Decision, DateOnly? EndDate, string? Reason)
    {
        public override string ToString() => nameof(DecisionInput);
    }

    /// <summary>Corps de <c>updateAffiliation</c> ; une valeur absente ne change rien.</summary>
    public sealed record AffiliationInput(string? Status, DateOnly? EndDate, bool? Revoked, string? Reason)
    {
        public override string ToString() => nameof(AffiliationInput);
    }

    public static void Map(RouteGroupBuilder users, IEndpointRouteBuilder app)
    {
        var requests = app.MapGroup("/api/backoffice/v1/affiliation-requests").WithTags("Utilisateurs");
        MapList(requests);
        MapDecision(requests);
        MapUpdate(users);
    }

    private static void MapList(RouteGroupBuilder group) =>
        group.MapGet(string.Empty, async (
                [FromQuery] string? status,
                [FromQuery] int? page,
                [FromQuery] int? pageSize,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var result = await bus.InvokeAsync<Result<AffiliationRequestPage>>(
                    new ListAffiliationRequestsQuery(status, page, pageSize), ct).ConfigureAwait(false);
                return result.ToHttpResult(ok => TypedResults.Ok(ok));
            })
            .WithName("listAffiliationRequests")
            .RequireAuthorization(Policies.Pol007)
            .Produces<AffiliationRequestPage>()
            .ProducesProblem(403);

    private static void MapDecision(RouteGroupBuilder group) =>
        group.MapPost("/{requestId:guid}/decision", async (
                Guid requestId, DecisionInput body, AccessCommandRunner runner, IMessageBus bus, CancellationToken ct) =>
            {
                var decided = await runner.RunAsync<DecidedAffiliation>(
                    new DecideAffiliationRequestCommand(requestId, body.Decision ?? string.Empty, body.EndDate, body.Reason),
                    decision => decision.ExternalId,
                    ct).ConfigureAwait(false);
                if (decided.IsFailure)
                {
                    return decided.ToHttpResult(_ => Results.Empty);
                }

                var request = await bus.InvokeAsync<Result<AffiliationRequestDto>>(
                    new GetAffiliationRequestQuery(requestId), ct).ConfigureAwait(false);
                return request.ToHttpResult(ok => TypedResults.Ok(ok));
            })
            .WithName("decideAffiliationRequest")
            .RequireAuthorization(Policies.Pol007)
            .Audits<DecideAffiliationRequestCommand>("affiliation-request", "requestId")
            .Produces<AffiliationRequestDto>()
            .ProducesProblem(403).ProducesProblem(404).ProducesProblem(409)
            .ProducesValidationProblem(422);

    private static void MapUpdate(RouteGroupBuilder users) =>
        users.MapPatch("/{userId:guid}/affiliations/{affiliationId:guid}", async (
                Guid userId, Guid affiliationId, AffiliationInput body, AccessCommandRunner runner, CancellationToken ct) =>
            {
                var updated = await runner.RunAsync<UpdatedAffiliation>(
                    new UpdateAffiliationCommand(
                        userId, affiliationId, body.Status, body.EndDate, body.Revoked, body.Reason ?? string.Empty),
                    result => result.ExternalId,
                    ct).ConfigureAwait(false);
                return updated.ToHttpResult(ok => TypedResults.Ok(ok.Affiliation));
            })
            .WithName("updateAffiliation")
            .RequireAuthorization(Policies.Pol007)
            .Audits<UpdateAffiliationCommand>("affiliation", "affiliationId")
            .Produces<AffiliationDto>()
            .ProducesProblem(403).ProducesProblem(404)
            .ProducesValidationProblem(422);
}
