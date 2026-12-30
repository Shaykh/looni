using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Net.Http.Headers;
using Pnmt.Access.Application.Roles;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Infrastructure;
using Pnmt.Infrastructure.Common.Auditing;
using Pnmt.Infrastructure.Common.Http;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;
using Wolverine;

namespace Pnmt.Access.Endpoints;

public static class UserEndpoints
{
    /// <summary>
    /// Corps de <c>updateUser</c> ; une valeur absente ne change rien. <c>accountEndDate</c> fait exception :
    /// présent à <c>null</c>, il retire la date.
    /// </summary>
    public sealed record UserUpdateInput(string? DisplayName, string? Status, string? ProviderCompany)
    {
        private readonly DateOnly? _accountEndDate;

        // La liaison n'appelle l'accesseur que si la propriété figure dans le corps.
        public DateOnly? AccountEndDate
        {
            get => _accountEndDate;
            init
            {
                _accountEndDate = value;
                HasAccountEndDate = true;
            }
        }

        [JsonIgnore]
        public bool HasAccountEndDate { get; private init; }

        public override string ToString() => nameof(UserUpdateInput);
    }

    /// <summary><c>UserInput</c> du contrat.</summary>
    public sealed record UserInput(
        string Email,
        string DisplayName,
        string? ProviderCompany,
        DateOnly? AccountEndDate,
        IReadOnlyList<RoleInput> RoleAssignments)
    {
        public override string ToString() => nameof(UserInput);
    }

    public const string Route = "/api/backoffice/v1/users";

    public static void Map(RouteGroupBuilder group)
    {
        MapList(group);
        MapCreate(group);
        MapGet(group);
        MapUpdate(group);
    }

    private static void MapList(RouteGroupBuilder group) =>
        group.MapGet(string.Empty, async (
                [FromQuery(Name = "q")] string? search,
                [FromQuery] string? role,
                [FromQuery] Guid? unitId,
                [FromQuery] string? status,
                [FromQuery] int? page,
                [FromQuery] int? pageSize,
                IMessageBus bus,
                CancellationToken ct) =>
            {
                var result = await bus.InvokeAsync<Result<UserPage>>(
                    new ListUsersQuery(new UserFilter(search, role, unitId, status), page, pageSize), ct).ConfigureAwait(false);
                return result.ToHttpResult(ok => TypedResults.Ok(ok));
            })
            .WithName("listUsers")
            .RequireAuthorization(Policies.Pol004)
            .Produces<UserPage>()
            .ProducesProblem(403);

    private static void MapCreate(RouteGroupBuilder group) =>
        group.MapPost(string.Empty, async (
                UserInput body, AccessCommandRunner runner, IMessageBus bus, CancellationToken ct) =>
            {
                var created = await runner.CreateAsync(
                    new CreateUserCommand(
                        body.Email,
                        body.DisplayName,
                        body.ProviderCompany,
                        body.AccountEndDate,
                        body.RoleAssignments),
                    ct).ConfigureAwait(false);
                if (created.IsFailure)
                {
                    return created.ToHttpResult(_ => Results.Empty);
                }

                var user = await bus.InvokeAsync<Result<UserDto>>(new GetUserQuery(created.Value.UserId), ct).ConfigureAwait(false);
                return user.ToHttpResult(ok => TypedResults.Created($"{Route}/{ok.Id}", ok));
            })
            .WithName("createUser")
            .RequireAuthorization(Policies.Pol004)
            .Audits<CreateUserCommand>()
            .Produces<UserDto>(201)
            .ProducesProblem(403).ProducesProblem(409).ProducesProblem(503)
            .ProducesValidationProblem(422);

    private static void MapGet(RouteGroupBuilder group) =>
        group.MapGet("/{userId:guid}", async (
                Guid userId, IMessageBus bus, HttpResponse response, CancellationToken ct) =>
            {
                var user = await bus.InvokeAsync<Result<UserDto>>(new GetUserQuery(userId), ct).ConfigureAwait(false);
                return user.ToHttpResult(ok => WithETag(response, ok));
            })
            .WithName("getUser")
            .RequireAuthorization(Policies.Pol004)
            .Produces<UserDto>()
            .ProducesProblem(403).ProducesProblem(404);

    private static void MapUpdate(RouteGroupBuilder group) =>
        group.MapPatch("/{userId:guid}", async (
                Guid userId,
                UserUpdateInput body,
                [FromHeader(Name = "If-Match")] string? ifMatch,
                AccessCommandRunner runner,
                IMessageBus bus,
                HttpResponse response,
                CancellationToken ct) =>
            {
                var expected = ETag.ParseRequired(ifMatch);
                if (expected.IsFailure)
                {
                    return expected.ToHttpResult(_ => Results.Empty);
                }

                var updated = await runner.RunAsync<UpdatedAccount>(
                    new UpdateUserCommand(
                        userId,
                        expected.Value,
                        body.DisplayName,
                        body.Status,
                        body.ProviderCompany,
                        body.AccountEndDate,
                        RemovesAccountEndDate: body is { HasAccountEndDate: true, AccountEndDate: null }),
                    account => account.ExternalId,
                    ct).ConfigureAwait(false);
                if (updated.IsFailure)
                {
                    return updated.ToHttpResult(_ => Results.Empty);
                }

                var user = await bus.InvokeAsync<Result<UserDto>>(new GetUserQuery(userId), ct).ConfigureAwait(false);
                return user.ToHttpResult(ok => WithETag(response, ok));
            })
            .WithName("updateUser")
            .RequireAuthorization(Policies.Pol004)
            .Audits<UpdateUserCommand>("user", "userId")
            .Produces<UserDto>()
            .ProducesProblem(403).ProducesProblem(404).ProducesProblem(409).ProducesProblem(412)
            .ProducesValidationProblem(422)
            .ProducesProblem(428);

    private static Ok<UserDto> WithETag(HttpResponse response, UserDto user)
    {
        response.Headers[HeaderNames.ETag] = ETag.Format(user.Version);
        return TypedResults.Ok(user);
    }
}
