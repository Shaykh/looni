using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Pnmt.Infrastructure.Common.Persistence;
using Pnmt.Notification.Application;
using Pnmt.Notification.Application.Jobs;
using Pnmt.Notification.Infrastructure;
using Pnmt.Notification.Templates;
using Wolverine;

namespace Pnmt.Notification;

public static class NotificationModule
{
    public const string Name = "notification";   // schéma PostgreSQL et préfixe producteur

    public static IServiceCollection AddNotificationModule(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddModuleDbContext<NotificationDbContext>(Name);
        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<SmtpOptions>().Bind(configuration.GetSection(SmtpOptions.SectionName));
        services.AddOptions<NotificationLinkOptions>().Bind(configuration.GetSection(NotificationLinkOptions.SectionName));
        // Inscriptions par type : ServiceLocationPolicy vaut NotAllowed.
        services.AddSingleton<INotificationDeliveries, NotificationDeliveries>();
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.AddSingleton<NotificationComposer>();
        services.ConfigureWolverine(options => options.UsePnmtNotificationTopology());
        return services;
    }

    /// <summary>
    /// Refuse le démarrage d'un hôte qui envoie les courriels sans serveur SMTP ni adresses des interfaces.
    /// </summary>
    public static IServiceCollection RequireNotificationDelivery(this IServiceCollection services)
    {
        services.AddOptions<SmtpOptions>()
            .Validate(
                options => options.IsComplete,
                "Pnmt:Smtp is incomplete: Host, Port, From and TimeoutSeconds (30 at most) are required, and Password with "
                + "UserName (environment variables Pnmt__Smtp__Host, Pnmt__Smtp__From, Pnmt__Smtp__Password).")
            .Validate(
                options => !options.SendsCredentialsInClear,
                "Pnmt:Smtp:UserName requires an encrypted connection (environment variable Pnmt__Smtp__Security: StartTls "
                + "or SslOnConnect).")
            .Validate<IHostEnvironment>(
                (options, environment) => environment.IsDevelopment()
                    || environment.IsEnvironment("Test")
                    || options.RequiresEncryption,
                "Pnmt:Smtp:Security must be StartTls or SslOnConnect outside Development and Test (environment variable "
                + "Pnmt__Smtp__Security).")
            .ValidateOnStart();
        services.AddOptions<NotificationLinkOptions>()
            .Validate(
                options => IsWebAddress(options.PortalBaseUrl) && IsWebAddress(options.BackofficeBaseUrl),
                "Pnmt:Notification is incomplete: PortalBaseUrl and BackofficeBaseUrl must be absolute http(s) addresses "
                + "(environment variables Pnmt__Notification__PortalBaseUrl, Pnmt__Notification__BackofficeBaseUrl).")
            .ValidateOnStart();
        return services;
    }

    /// <summary>Purge quotidienne de l'historique d'envoi, pour le seul profil <c>background</c> des workers.</summary>
    public static IServiceCollection AddNotificationDailyJobs(this IServiceCollection services)
    {
        services.AddHostedService<NotificationHistoryPurgeJob>();
        return services;
    }

    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder app)
        => app;

    private static bool IsWebAddress(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal)
            || string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal));
}
