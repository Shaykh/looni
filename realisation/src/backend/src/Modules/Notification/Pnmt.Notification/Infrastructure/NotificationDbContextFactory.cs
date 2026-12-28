using Pnmt.Infrastructure.Common.Persistence;

namespace Pnmt.Notification.Infrastructure;

/// <summary>Fabrique de <c>dotnet ef</c>.</summary>
public sealed class NotificationDbContextFactory()
    : ModuleDesignTimeDbContextFactory<NotificationDbContext>(NotificationModule.Name);
