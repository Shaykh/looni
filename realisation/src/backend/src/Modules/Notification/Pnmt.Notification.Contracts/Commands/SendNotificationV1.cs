using Pnmt.SharedKernel.Messaging;

namespace Pnmt.Notification.Contracts.Commands;

/// <summary>Envoi d'un courriel à un destinataire (catalogue §6).</summary>
/// <param name="Variables">
/// Identifiants, codes et dates seulement : adresse, noms et motif se lisent à l'envoi, par les interfaces des modules.
/// </param>
[IntegrationCommand("notification.send.v1", SendNotificationV1.QueueName, DataClassification.Personal)]
public sealed record SendNotificationV1(
    string TemplateCode, Guid RecipientUserId, IReadOnlyDictionary<string, string> Variables)
{
    public const string QueueName = "pnmt.notification.send";
}
