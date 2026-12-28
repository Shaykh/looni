using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Pnmt.Access.Application.Roles;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Infrastructure;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Http;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;
using Wolverine;

namespace Pnmt.Access.Endpoints;

public static class RoleAssignmentEndpoints
{
    /// <summary>Corps de <c>confirmRoleAssignments</c>.</summary>
    public sealed record ConfirmationInput(IReadOnlyList<Guid> AssignmentIds);

    public const string ConfirmationsRoute = "/api/backoffice/v1/role-assignments/confirmations";

    /// <param name="users">Groupe des comptes.</param>
    /// <param name="app">Racine, pour la confirmation.</param>
    public static void Map(RouteGroupBuilder users, IEndpointRouteBuilder app)
    {
        users.MapPost("/{userId:guid}/role-assignments", async (
                Guid userId, RoleInput body, AccessCommandRunner runner, CancellationToken ct) =>
            {
                var assigned = await runner.RunAsync<AssignedRole>(
                    new AssignRoleCommand(userId, body.Role, body.ScopeUnitId, body.EndDate),
                    role => role.ExternalId,
                    ct).ConfigureAwait(false);
                return assigned.ToHttpResult(ok => TypedResults.Created(
                    $"{UserEndpoints.Route}/{userId}/role-assignments/{ok.Assignment.Id}", ok.Assignment));
            })
            .WithName("assignRole")
            .RequireAuthorization(Policies.Pol004)
            .Audits<AssignRoleCommand>("user", "userId")
            .Produces<RoleAssignmentDto>(201)
            .ProducesProblem(403).ProducesProblem(404).ProducesProblem(409)
            .ProducesValidationProblem(422);

        users.MapDelete("/{userId:guid}/role-assignments/{assignmentId:guid}", async (
                Guid userId, Guid assignmentId, AccessCommandRunner runner, CancellationToken ct) =>
            {
                var revoked = await runner.RunAsync<RevokedRole>(
                    new RevokeRoleCommand(userId, assignmentId), role => role.ExternalId, ct).ConfigureAwait(false);
                return revoked.ToHttpResult(_ => TypedResults.NoContent());
            })
            .WithName("revokeRole")
            .RequireAuthorization(Policies.Pol004)
            .Audits<RevokeRoleCommand>("role-assignment", "assignmentId")
            .Produces(204)
            .ProducesProblem(403).ProducesProblem(404).ProducesProblem(409);

        app.MapPost(ConfirmationsRoute, async (ConfirmationInput body, IMessageBus bus, CancellationToken ct) =>
            {
                var confirmed = await bus.InvokeAsync<Result<ConfirmedAssignments>>(
                    new ConfirmRoleAssignmentsCommand(body.AssignmentIds ?? []), ct).ConfigureAwait(false);
                return confirmed.ToHttpResult(ok => TypedResults.Ok(ok));
            })
            .WithTags("Utilisateurs")
            .WithName("confirmRoleAssignments")
            .RequireAuthorization(Policies.Pol004)
            .Audits<ConfirmRoleAssignmentsCommand>()
            .Produces<ConfirmedAssignments>()
            .ProducesProblem(403)
            .ProducesValidationProblem(422);
    }
}
