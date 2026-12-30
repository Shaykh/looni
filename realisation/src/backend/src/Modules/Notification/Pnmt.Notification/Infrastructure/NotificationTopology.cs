using Pnmt.Infrastructure.Common.Messaging;
using Pnmt.Notification.Contracts.Commands;
using Wolverine;
using Wolverine.RabbitMQ;
using Wolverine.RabbitMQ.Internal;

namespace Pnmt.Notification.Infrastructure;

/// <summary>
/// Files quorum du module (catalogue §2), avec leur file de rejet <c>.dlq</c>. Déclarées par tous les hôtes,
/// écoutées par le seul profil <c>background</c>.
/// </summary>
public static class NotificationTopology
{
    public const string RoleQueue = "pnmt.notification.role-changed";
    public const string AffiliationRequestedQueue = "pnmt.notification.affiliation-requested";
    public const string AffiliationDecidedQueue = "pnmt.notification.affiliation-decided";
    public const string AffiliationExpiringQueue = "pnmt.notification.affiliation-expiring";

    public const string ProviderExpiringQueue = "pnmt.notification.provider-account-expiring";

    public const string DeadLetterSuffix = ".dlq";

    /// <summary>Relivraisons sans acquittement avant rejet (catalogue §2), sur chaque file quorum.</summary>
    public const int DeliveryLimit = 20;

    public static void UsePnmtNotificationTopology(this WolverineOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        Listen(options, RoleQueue, MessagingSetup.EventsExchange, "access.role-assigned.v1", "access.role-revoked.v1");
        Listen(options, AffiliationRequestedQueue, MessagingSetup.EventsExchange, "access.affiliation-requested.v1");
        Listen(options, AffiliationDecidedQueue, MessagingSetup.EventsExchange, "access.affiliation-request-decided.v1");
        Listen(options, AffiliationExpiringQueue, MessagingSetup.EventsExchange, "access.affiliation-expiring.v1");
        Listen(options, ProviderExpiringQueue, MessagingSetup.EventsExchange, "access.provider-account-expiring.v1");
        Listen(options, SendNotificationV1.QueueName, MessagingSetup.CommandsExchange, SendNotificationV1.QueueName);
    }

    private static void Listen(WolverineOptions options, string queue, string exchange, params string[] routingKeys)
    {
        options.ListenToRabbitQueue(queue, declared =>
            {
                foreach (var key in routingKeys)
                {
                    declared.BindExchange(exchange, key);
                }
            })
            .QueueType(QueueType.quorum)
            .DeadLetterQueueing(new DeadLetterQueue(queue + DeadLetterSuffix));

        var queues = options.Transports.GetOrCreate<RabbitMqTransport>().Queues;

        // Wolverine déclare la file de rejet en classic : sans réplication, ses messages se perdraient avec le nœud.
        var deadLetters = queues[queue + DeadLetterSuffix];
        deadLetters.QueueType = QueueType.quorum;

        // Au-delà, le courtier publie sur l'exchange de rejet de la file (fanout, posé par Wolverine) : la file .dlq
        // pour une file de consommation ; wolverine-dead-letter-queue pour une file .dlq relue puis remise trop de fois.
        queues[queue].Arguments["x-delivery-limit"] = DeliveryLimit;
        deadLetters.Arguments["x-delivery-limit"] = DeliveryLimit;
    }
}
