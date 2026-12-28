using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Pnmt.Infrastructure.Common.Auditing;

public static class AuditedEndpointExtensions
{
    /// <summary>
    /// Déclare la commande auditée qu'exécute un endpoint d'écriture : un 403 prononcé par sa politique, avant
    /// d'atteindre le bus, produit alors une entrée <c>denied</c> sous l'action de la commande.
    /// </summary>
    /// <param name="builder">Endpoint.</param>
    /// <param name="resourceType">Type de la ressource désignée par la route, le même que celui du handler.</param>
    /// <param name="routeKey">Paramètre de route de son identifiant ; fourni avec <paramref name="resourceType"/>.</param>
    public static RouteHandlerBuilder Audits<TCommand>(
        this RouteHandlerBuilder builder, string? resourceType = null, string? routeKey = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        if ((resourceType is null) != (routeKey is null))
        {
            throw new ArgumentException("The resource type and its route key go together.", nameof(routeKey));
        }

        var action = typeof(TCommand).GetCustomAttribute<AuditedAttribute>()?.Action
            ?? throw new InvalidOperationException($"Command '{typeof(TCommand).FullName}' is not marked with [Audited].");

        var metadata = new AuditedEndpointMetadata(action, resourceType, routeKey);
        return builder.WithMetadata(metadata);
    }
}
