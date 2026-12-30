using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Pnmt.Notification.Domain;

namespace Pnmt.Notification.Infrastructure.Configurations;

internal sealed class NotificationRecordConfiguration : IEntityTypeConfiguration<NotificationRecord>
{
    public void Configure(EntityTypeBuilder<NotificationRecord> builder)
    {
        builder.ToTable("notification", table => table.HasCheckConstraint(
            "ck_notification_status", "status IN ('pending', 'sent', 'failed', 'skipped')"));
        builder.HasKey(n => n.Id).HasName("pk_notification");
        builder.Property(n => n.Id).ValueGeneratedNever();
        builder.Property(n => n.TemplateCode).HasMaxLength(NotificationRecord.TemplateCodeMaxLength);
        builder.Property(n => n.Status).HasMaxLength(10).HasConversion(
            status => status.ToString().ToLowerInvariant(),
            code => Enum.Parse<NotificationStatus>(code, true));
        builder.Ignore(n => n.IsSettled);
        builder.HasIndex(n => n.CreatedAt).HasDatabaseName("ix_notification_created_at");
        builder.HasIndex(n => new { n.SourceEventId, n.TemplateCode, n.RecipientUserId })
            .IsUnique()
            .HasDatabaseName("ux_notification_source_template_recipient");
    }
}
