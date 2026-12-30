using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Pnmt.Infrastructure.Common.Http;
using Pnmt.Infrastructure.Common.Persistence;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;
using Wolverine;

namespace Pnmt.IntegrationTests.Platform;

/// <summary>Routes d'essai, écrites comme le feront les endpoints des modules.</summary>
internal sealed class LedgerEndpoints : IStartupFilter
{
    public const string Entries = "/test/entries";
    public const string LocalMessages = "/test/local-messages";
    public const string Restricted = "/test/restricted";
    public const string MfaRestricted = "/test/mfa-restricted";
    public const string MfaPolicy = "test-mfa";

    private static readonly Dictionary<string, Error> Conflicts = new(StringComparer.Ordinal)
    {
        [LedgerDbContext.UniqueCodeIndex] = new Error(
            ErrorCodes.DisciplineDuplicateCode, "Code déjà utilisé.", ErrorCategory.Conflict),
    };

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        next(app);
        app.UseEndpoints(endpoints =>
        {
            endpoints.MapPost(Entries, async (RecordEntry command, IMessageBus bus, CancellationToken ct) =>
            {
                var result = await UniqueViolation.GuardAsync(() => bus.InvokeAsync<Result>(command, ct), Conflicts);
                return result.ToHttpResult(() => Results.Created($"{Entries}/{command.Id}", value: null));
            });
            endpoints.MapPost($"{LocalMessages}/{{id:guid}}", async (Guid id, IMessageBus bus) =>
            {
                await bus.PublishAsync(new KeepLocal(id));
                return Results.Accepted();
            });
            endpoints.MapGet(Restricted, () => Results.Ok()).RequireAuthorization(Policies.Pol001);
            endpoints.MapGet(MfaRestricted, () => Results.Ok()).RequireAuthorization(MfaPolicy);
        });
    };
}
