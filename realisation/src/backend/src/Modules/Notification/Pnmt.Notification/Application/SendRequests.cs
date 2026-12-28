using System.Globalization;
using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Notification.Contracts.Commands;
using Pnmt.Notification.Templates;

namespace Pnmt.Notification.Application;

/// <summary>Une commande d'envoi par destinataire : une reprise ne renvoie pas les courriels déjà partis.</summary>
internal static class SendRequests
{
    public static Task SendAsync(
        this IIntegrationCommandPublisher commands,
        string templateCode,
        Guid recipientUserId,
        IIntegrationEventEnvelope cause,
        CancellationToken ct,
        params (string Name, object? Value)[] variables) =>
        commands.PublishAsync(
            new SendNotificationV1(
                templateCode,
                recipientUserId,
                variables
                    .Where(variable => variable.Value is not null)
                    .ToDictionary(variable => variable.Name, variable => Format(variable.Value!), StringComparer.Ordinal)),
            cause,
            ct);

    private static string Format(object value) => value switch
    {
        DateOnly date => date.ToString(TemplateVariables.DateFormat, CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)!,
    };
}
