using static BizConnect.Notification.Infrastructure.Persistence.Configurations.NotificationConfigurationSupport;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NotificationRecord = BizConnect.Notification.Domain.Entities.Notification;

namespace BizConnect.Notification.Infrastructure.Persistence.Configurations;

public sealed class NotificationConfiguration : IEntityTypeConfiguration<NotificationRecord>
{
    public void Configure(EntityTypeBuilder<NotificationRecord> builder)
    {
        builder.ToTable("notification");
        builder.HasKey(nameof(NotificationRecord.NotificationId));
        builder.Property<Guid>(nameof(NotificationRecord.NotificationId)).ValueGeneratedNever();
        Text(builder, "SourceService", 100);
        Text(builder, "TemplateCode", 120, false);
        Text(builder, "Title", 300, false);
        Text(builder, "SourceObjectType", 80, false);
        builder.Property(e => e.Body).HasColumnType("text");
        builder.HasIndex(e => new { e.TenantId, e.CreatedAt });
        // One producer event creates at most one notification (in-app producer idempotency).
        builder.HasIndex(e => new { e.SourceService, e.SourceEventId }).IsUnique().HasFilter("source_event_id IS NOT NULL");
        Text(builder, "TopicCode", 120);
    }
}
