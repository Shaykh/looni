using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Pnmt.Access.Infrastructure;
using Pnmt.Infrastructure.Common.Http;
using Pnmt.Infrastructure.Common.Persistence;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;
using Wolverine;

namespace Pnmt.IntegrationTests.Security;

/// <summary>Routes d'essai : aucune n'existe dans l'API réelle.</summary>
internal sealed class SecurityEndpoints : IStartupFilter
{
    /// <summary>Politiques définies à la Task 8.</summary>
    public static readonly string[] Defined =
    [
        Policies.Pol001, Policies.Pol002, Policies.Pol003, Policies.Pol004, Policies.Pol005,
        Policies.Pol006, Policies.Pol007, Policies.Pol008, Policies.Pol034,
    ];

    public static string Policy(string policy) => $"/test/policies/{policy}";

    public static string Scope(string policy, Guid unitId) => $"/test/scope/{policy}/{unitId}";

    public static string List(string policy) => $"/test/scoped-assignments/{policy}";

    public const string Me = "/test/me";

    public const string Names = "/test/names";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        next(app);
        app.UseEndpoints(endpoints =>
        {
            foreach (var policy in Defined)
            {
                endpoints.MapGet(Policy(policy), () => Results.Ok()).RequireAuthorization(policy);
                endpoints.MapGet($"/test/scope/{policy}/{{unitId:guid}}", async (Guid unitId, IMessageBus bus, CancellationToken ct) =>
                {
                    var result = await bus.InvokeAsync<Result>(new CheckScopeForTest(unitId), ct);
                    return result.ToHttpResult(() => Results.Ok());
                }).RequireAuthorization(policy);
                endpoints.MapGet(List(policy), async (AccessDbContext db, IScopeFilter filter, CancellationToken ct) =>
                {
                    var query = filter
                        .Apply(db.RoleAssignments.AsNoTracking(), a => a.ScopeUnitId, db.Set<UnitDescendant>())
                        .Select(a => a.Id);
                    return Results.Ok(new ScopedList(await query.ToListAsync(ct), query.ToQueryString()));
                }).RequireAuthorization(policy);
            }

            endpoints.MapPost(Names, async (RenameForTest command, IMessageBus bus, CancellationToken ct) =>
            {
                var result = await bus.InvokeAsync<Result>(command, ct);
                return result.ToHttpResult(() => Results.Ok());
            }).RequireAuthorization();

            endpoints.MapGet(Me, (ICurrentUser user) => Results.Ok(new CurrentUserProbe(
                user.UserId, [.. user.UsableRoles], [.. user.Affiliations.Select(a => a.InstitutionId)])))
                .RequireAuthorization();
        });
    };
}
