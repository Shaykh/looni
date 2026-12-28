using Microsoft.EntityFrameworkCore;
using Pnmt.Infrastructure.Common.Scheduling;
using Pnmt.Notification.Domain;

namespace Pnmt.Notification.Infrastructure;

/// <summary>Schéma <c>notification</c> (DAT §8.8).</summary>
public sealed class NotificationDbContext(DbContextOptions<NotificationDbContext> options) : DbContext(options)
{
    public DbSet<NotificationRecord> Notifications => Set<NotificationRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.HasDefaultSchema(NotificationModule.Name);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NotificationDbContext).Assembly);
        modelBuilder.MapScheduledJobs();
    }
}
