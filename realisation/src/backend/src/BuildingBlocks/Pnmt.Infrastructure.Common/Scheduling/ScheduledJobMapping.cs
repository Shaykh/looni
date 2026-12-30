using Microsoft.EntityFrameworkCore;

namespace Pnmt.Infrastructure.Common.Scheduling;

public static class ScheduledJobMapping
{
    /// <summary>Déclare la table dans le schéma du module ; <see cref="DailyJob"/> la lit et l'écrit en SQL.</summary>
    public static ModelBuilder MapScheduledJobs(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<ScheduledJob>(job =>
        {
            job.ToTable("scheduled_job");
            job.HasKey(j => j.Name).HasName("pk_scheduled_job");
            job.Property(j => j.Name).HasMaxLength(ScheduledJob.NameMaxLength);
        });
        return modelBuilder;
    }
}
