using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Pnmt.Access.Application.Affiliations;
using Pnmt.Access.Application.Profile;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Infrastructure;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Http;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;
using Wolverine;

namespace Pnmt.Access.Endpoints;

public static class MyProfileEndpoints
{
    public sealed record PreferencesInput(bool? Email, bool? InApp);

    /// <summary><c>MyProfileUpdate</c> du contrat.</summary>
    public sealed record ProfileInput(string? DisplayName, PreferencesInput? NotificationPreferences)
    {
        public override string ToString() => nameof(ProfileInput);
    }

    /// <summary>Corps de <c>requestAffiliation</c>.</summary>
    public sealed record AffiliationRequestInput(Guid? InstitutionId, string? Status, string? StudentNumber, string? Comment)
    {
        public override string ToString() => nameof(AffiliationRequestInput);
    }

    public const string Route = "/api/public/v1/me";

    public static void Map(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup(Route).WithTags("Public - Profil");
        MapGet(group);
        MapUpdate(group);
        MapRequestAffiliation(group);
    }

    private static void MapGet(RouteGroupBuilder group) =>
        group.MapGet(string.Empty, async (IMessageBus bus, CancellationToken ct) =>
            {
                var profile = await bus.InvokeAsync<Result<MyProfileDto>>(new GetMyProfileQuery(), ct).ConfigureAwait(false);
                return profile.ToHttpResult(ok => TypedResults.Ok(ok));
            })
            .WithName("getMyProfile")
            .RequireAuthorization(Policies.Pol034)
            .Produces<MyProfileDto>()
            .ProducesProblem(403);

    private static void MapUpdate(RouteGroupBuilder group) =>
        group.MapPatch(string.Empty, async (
                ProfileInput body, AccessCommandRunner runner, IMessageBus bus, CancellationToken ct) =>
            {
                var updated = await runner.RunAsync<UpdatedAccount>(
                    new UpdateMyProfileCommand(
                        body.DisplayName, body.NotificationPreferences?.Email, body.NotificationPreferences?.InApp),
                    account => account.ExternalId,
                    ct).ConfigureAwait(false);
                if (updated.IsFailure)
                {
                    return updated.ToHttpResult(_ => Results.Empty);
                }

                var profile = await bus.InvokeAsync<Result<MyProfileDto>>(new GetMyProfileQuery(), ct).ConfigureAwait(false);
                return profile.ToHttpResult(ok => TypedResults.Ok(ok));
            })
            .WithName("updateMyProfile")
            .RequireAuthorization(Policies.Pol034)
            .Audits<UpdateMyProfileCommand>()
            .Produces<MyProfileDto>()
            .ProducesProblem(403)
            .ProducesValidationProblem(422);

    private static void MapRequestAffiliation(RouteGroupBuilder group) =>
        group.MapPost("/affiliation-requests", async (
                AffiliationRequestInput body, AccessCommandRunner runner, IMessageBus bus, CancellationToken ct) =>
            {
                var created = await runner.RunAsync<RequestedAffiliation>(
                    new RequestAffiliationCommand(
                        body.InstitutionId ?? Guid.Empty, body.Status ?? string.Empty, body.StudentNumber, body.Comment),
                    requested => requested.ExternalId,
                    ct).ConfigureAwait(false);
                if (created.IsFailure)
                {
                    return created.ToHttpResult(_ => Results.Empty);
                }

                var request = await bus.InvokeAsync<Result<AffiliationRequestDto>>(
                    new GetMyAffiliationRequestQuery(created.Value.RequestId), ct).ConfigureAwait(false);
                return request.ToHttpResult(ok => TypedResults.Created((string?)null, ok));
            })
            .WithName("requestAffiliation")
            .RequireAuthorization(Policies.Pol034)
            .Audits<RequestAffiliationCommand>()
            .Produces<AffiliationRequestDto>(201)
            .ProducesProblem(403).ProducesProblem(409)
            .ProducesValidationProblem(422);
}
