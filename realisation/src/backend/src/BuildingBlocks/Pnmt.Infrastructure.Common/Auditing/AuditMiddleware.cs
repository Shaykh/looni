using System.Diagnostics;
using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Pnmt.Infrastructure.Common.Security;
using Pnmt.SharedKernel;
using Wolverine;
using Wolverine.Runtime;

namespace Pnmt.Infrastructure.Common.Auditing;

/// <summary>
/// Appelé par le code que Wolverine génère pour une commande <see cref="AuditedAttribute"/> (voir
/// <see cref="AuditPolicy"/>). Succès : le message d'audit part dans l'Outbox de la commande, donc avec sa
/// transaction. Résultat en échec ou exception : il est envoyé hors transaction, après elle.
/// </summary>
public static partial class AuditMiddleware
{
    private const int UserAgentMaxLength = 512;

    public static IAuditContext Begin(
        IMessageContext context,
        ICurrentUser currentUser,
        IHttpContextAccessor httpContextAccessor,
        IWolverineRuntime runtime,
        TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(currentUser);
        ArgumentNullException.ThrowIfNull(httpContextAccessor);

        var action = context.Envelope!.Message!.GetType().GetCustomAttribute<AuditedAttribute>()!.Action;
        var ambient = Ambient(action, currentUser, httpContextAccessor.HttpContext);

        return new AuditContext(ambient, runtime, clock);
    }

    /// <summary>Ce que l'entrée tient de la requête et non de la commande : acteur, adresse, agent, corrélation.</summary>
    internal static RecordAuditEntry Ambient(string action, ICurrentUser currentUser, HttpContext? request)
    {
        var userAgent = request?.Request.Headers.UserAgent.ToString();

        return new RecordAuditEntry
        {
            Action = action,
            ActorUserId = currentUser.UserId,
            ActorRoles = [.. currentUser.UsableRoles],
            Ip = request?.Connection.RemoteIpAddress?.ToString(),
            UserAgent = string.IsNullOrEmpty(userAgent)
                ? null
                : userAgent[..Math.Min(userAgent.Length, UserAgentMaxLength)],
            CorrelationId = Activity.Current?.Id ?? Guid.CreateVersion7().ToString(),
        };
    }

    /// <summary>Après le handler et avant l'enregistrement : un handler sans <see cref="Result"/> a réussi.</summary>
    public static ValueTask CompleteAsync(IAuditContext audit, IMessageContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.PublishAsync(((AuditContext)audit).ToEntry(AuditOutcome.Success));
    }

    /// <summary>Un échec est seulement retenu : <see cref="RejectedAsync"/> le trace après la transaction.</summary>
    public static ValueTask CompleteWithResultAsync(Result result, IAuditContext audit, IMessageContext context)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.IsSuccess)
        {
            return CompleteAsync(audit, context);
        }

        ((AuditContext)audit).Rejection = result.Error;
        return ValueTask.CompletedTask;
    }

    public static Task RejectedAsync(IAuditContext audit, ILogger logger)
    {
        var trail = (AuditContext)audit;
        if (trail.Rejection is not { } error)
        {
            return Task.CompletedTask;
        }

        var denied = error.Category is ErrorCategory.Forbidden or ErrorCategory.Unauthorized;
        return SendOutsideTransactionAsync(trail, denied ? AuditOutcome.Denied : AuditOutcome.Failed, logger);
    }

    /// <summary>Exception du handler ou de l'enregistrement ; l'appelant la relance.</summary>
    public static Task FailedAsync(IAuditContext audit, ILogger logger) =>
        SendOutsideTransactionAsync((AuditContext)audit, AuditOutcome.Failed, logger);

    // Bus neuf : celui de la commande est lié à sa transaction, annulée ou déjà validée.
    private static async Task SendOutsideTransactionAsync(AuditContext audit, string outcome, ILogger logger)
    {
        try
        {
            await new MessageBus(audit.Runtime).PublishAsync(audit.ToEntry(outcome)).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            // La réponse de la commande (403, 409, erreur d'origine) ne doit pas être masquée par la trace.
            LogEntryLost(logger, exception, audit.Action, outcome);
        }
    }

    [LoggerMessage(Level = LogLevel.Critical, Message = "Audit entry lost (action {Action}, outcome {Outcome})")]
    private static partial void LogEntryLost(ILogger logger, Exception exception, string action, string outcome);
}
