using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;
using Pnmt.Access.Application.Identity;
using Pnmt.Access.Application.Users;
using Pnmt.Access.Infrastructure;

namespace Pnmt.Api.Commands;

/// <summary>
/// <c>Pnmt.Api --bootstrap-admin</c> : crée le premier <c>national-admin</c> (RG-027) au courriel de
/// <c>PNMT_BOOTSTRAP_ADMIN_EMAIL</c>, jamais affiché, puis s'arrête.
/// </summary>
internal static partial class BootstrapAdminCommand
{
    public const string Argument = "--bootstrap-admin";

    public const string EmailKey = "PNMT_BOOTSTRAP_ADMIN_EMAIL";

    private const int Failed = 1;
    private const int ActivationPending = 2;

    private static readonly TimeSpan ActivationTimeout = TimeSpan.FromSeconds(60);

    /// <returns>
    /// 0 : compte créé et courriel d'activation demandé ; 1 : rien n'est créé ; 2 : compte créé, activation en
    /// attente dans la file durable.
    /// </returns>
    public static async Task<int> RunAsync(WebApplication app)
    {
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(BootstrapAdminCommand).FullName!);
        if (app.Configuration[EmailKey] is not { Length: > 0 } email)
        {
            LogMissingEmail(logger, EmailKey);
            return Failed;
        }

        var monitor = app.Services.GetRequiredService<IdentitySyncMonitor>();
        monitor.Track();
        try
        {
            await app.StartAsync().ConfigureAwait(false);
            try
            {
                var scope = app.Services.CreateAsyncScope();
                await using (scope.ConfigureAwait(false))
                {
                    var created = await scope.ServiceProvider.GetRequiredService<AccessCommandRunner>()
                        .CreateAsync(new BootstrapNationalAdminCommand(email), app.Lifetime.ApplicationStopping).ConfigureAwait(false);
                    if (created.IsFailure)
                    {
                        LogRefused(logger, created.Error.Code);
                        return Failed;
                    }

                    try
                    {
                        await monitor.WaitAsync(created.Value.UserId, ActivationTimeout).ConfigureAwait(false);
                    }
                    catch (TimeoutException)
                    {
                        LogActivationPending(logger, created.Value.UserId);
                        return ActivationPending;
                    }

                    LogCreated(logger, created.Value.UserId);
                    return 0;
                }
            }
            finally
            {
                await app.StopAsync().ConfigureAwait(false);
            }
        }
        catch (OptionsValidationException exception)
        {
            // Messages écrits par l'application : ils nomment la configuration attendue, sans aucune valeur.
            LogConfiguration(logger, string.Join(" ", exception.Failures));
            return Failed;
        }
        catch (Exception exception)
        {
            // Le type seul : un message d'exception pourrait reprendre une valeur saisie.
            LogFailed(logger, exception.GetType().Name);
            return Failed;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Bootstrap refused: {Variable} is not set")]
    private static partial void LogMissingEmail(ILogger logger, string variable);

    [LoggerMessage(Level = LogLevel.Error, Message = "Bootstrap refused, nothing created: {Failures}")]
    private static partial void LogConfiguration(ILogger logger, string failures);

    [LoggerMessage(Level = LogLevel.Error, Message = "Bootstrap refused ({Code})")]
    private static partial void LogRefused(ILogger logger, string code);

    [LoggerMessage(Level = LogLevel.Error, Message = "Bootstrap failed ({Error})")]
    private static partial void LogFailed(ILogger logger, string error);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "National administrator {UserId} created; the activation email is queued and will be sent once the "
            + "identity provider answers")]
    private static partial void LogActivationPending(ILogger logger, Guid userId);

    [LoggerMessage(Level = LogLevel.Information, Message = "National administrator {UserId} created")]
    private static partial void LogCreated(ILogger logger, Guid userId);
}
