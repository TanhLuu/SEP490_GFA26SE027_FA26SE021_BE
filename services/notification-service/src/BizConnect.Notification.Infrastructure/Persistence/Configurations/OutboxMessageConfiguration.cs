using static BizConnect.Notification.Infrastructure.Persistence.Configurations.NotificationConfigurationSupport;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NotificationRecord = BizConnect.Notification.Domain.Entities.Notification;

namespace BizConnect.Notification.Infrastructure.Persistence.Configurations;

public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("outbox_message");
        builder.HasKey(nameof(OutboxMessage.EventId));
        builder.Property<Guid>(nameof(OutboxMessage.EventId)).ValueGeneratedNever();
        Text(builder, "EventType", 150);
        Text(builder, "AggregateType", 100, false);
        builder.Property(e => e.Payload).HasColumnType("jsonb").IsRequired();
        builder.Property(e => e.LastError).HasColumnType("text");
        Enum<OutboxMessage, OutboxStatus>(builder, "Status", "status");
        Check(builder, "payload", "payload_version > 0 AND retry_count >= 0 AND jsonb_typeof(payload) = 'object'");
        Check(builder, "time", "published_at IS NULL OR published_at >= occurred_at");
        builder.HasIndex(e => new { e.Status, e.OccurredAt });
    }
}
