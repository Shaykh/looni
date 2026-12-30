using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Pnmt.Infrastructure.Common.Http;
using Pnmt.Infrastructure.Common.Persistence;
using Pnmt.IntegrationTests.Platform;
using Pnmt.SharedKernel;
using Wolverine;

namespace Pnmt.IntegrationTests.Audit;

/// <summary>Routes d'essai des commandes auditées.</summary>
internal sealed class AuditEndpoints : IStartupFilter
{
    public const string Records = "/test/audited-records";

    /// <summary>Adresse du client simulé : le serveur de test n'en fournit pas.</summary>
    public const string ClientAddress = "198.51.100.23";

    private static readonly Dictionary<string, Error> Conflicts = new(StringComparer.Ordinal)
    {
        [LedgerDbContext.UniqueCodeIndex] = new Error(
            ErrorCodes.DisciplineDuplicateCode, "Code déjà utilisé.", ErrorCategory.Conflict),
    };

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, following) =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse(ClientAddress);
            return following(context);
        });
        next(app);
        app.UseEndpoints(endpoints => endpoints.MapPost(
            Records,
            async (AuditedRecord command, IMessageBus bus, CancellationToken ct) =>
            {
                var result = await UniqueViolation.GuardAsync(() => bus.InvokeAsync<Result>(command, ct), Conflicts);
                return result.ToHttpResult(() => Results.Ok());
            }));
    };
}
