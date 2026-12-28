using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pnmt.Infrastructure.Common.Security;
using Wolverine;
using Wolverine.Runtime;

namespace Pnmt.Infrastructure.Common.Auditing;

/// <summary>
/// Trace le 403 d'une politique d'endpoint (Sécurité §10) : la commande n'atteint pas le bus, donc
/// <see cref="AuditMiddleware"/> ne voit rien. Les refus rendus par un handler restent tracés par ce dernier seul.
/// </summary>
public static partial class EndpointDenialAudit
{
    private const string LoggerName = "Pnmt.Audit";

    /// <summary>Sans effet hors d'un endpoint d'écriture déclaré par <c>Audits</c>. N'échoue jamais.</summary>
    public static async Task RecordAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.GetEndpoint()?.Metadata.GetMetadata<AuditedEndpointMetadata>() is not { } audited
            || HttpMethods.IsGet(context.Request.Method)
            || HttpMethods.IsHead(context.Request.Method))
        {
            return;
        }

        try
        {
            var services = context.RequestServices;
            var resourceId = audited.RouteKey is { } key
                && Guid.TryParse(context.Request.RouteValues[key] as string, out var id)
                    ? id
                    : (Guid?)null;
            var entry = AuditMiddleware.Ambient(audited.Action, services.GetRequiredService<ICurrentUser>(), context) with
            {
                Id = Guid.CreateVersion7(),
                OccurredAt = services.GetRequiredService<TimeProvider>().GetUtcNow(),
                ResourceType = resourceId is null ? null : audited.ResourceType,
                ResourceId = resourceId,
                Outcome = AuditOutcome.Denied,
            };

            await new MessageBus(services.GetRequiredService<IWolverineRuntime>()).PublishAsync(entry).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            // La réponse 403 ne dépend pas de la trace.
            var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(LoggerName);
            LogEntryLost(logger, exception, audited.Action);
        }
    }

    [LoggerMessage(Level = LogLevel.Critical, Message = "Audit entry lost (action {Action}, outcome denied)")]
    private static partial void LogEntryLost(ILogger logger, Exception exception, string action);
}
