using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Pnmt.Notification;

public static class NotificationModule
{
    public const string Name = "notification";   // schéma PostgreSQL et préfixe producteur

    public static IServiceCollection AddNotificationModule(this IServiceCollection services, IConfiguration configuration)
        => services;

    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder app)
        => app;
}
