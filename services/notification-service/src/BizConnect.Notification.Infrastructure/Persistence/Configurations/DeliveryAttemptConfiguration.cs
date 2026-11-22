using static BizConnect.Notification.Infrastructure.Persistence.Configurations.NotificationConfigurationSupport;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NotificationRecord = BizConnect.Notification.Domain.Entities.Notification;

namespace BizConnect.Notification.Infrastructure.Persistence.Configurations;

public sealed class DeliveryAttemptConfiguration : IEntityTypeConfiguration<DeliveryAttempt>
{
    public void Configure(EntityTypeBuilder<DeliveryAttempt> builder)
    {
        builder.ToTable("delivery_attempt");
        builder.HasKey(nameof(DeliveryAttempt.DeliveryAttemptId));
        builder.Property<Guid>(nameof(DeliveryAttempt.DeliveryAttemptId)).ValueGeneratedNever();
        Enum<DeliveryAttempt, NotificationChannel>(builder, "Channel", "channel");
        Enum<DeliveryAttempt, DeliveryStatus>(builder, "Status", "status");
        Text(builder, "ErrorCode", 100, false);
        Check(builder, "sequence_time", "attempt_no > 0 AND (delivered_at IS NULL OR delivered_at >= attempted_at)");
        builder.HasIndex(e => new { e.NotificationRecipientId, e.Channel, e.AttemptNo }).IsUnique();
        builder.HasIndex(e => new { e.Status, e.AttemptedAt });
        builder.HasOne<NotificationRecipient>().WithMany().HasForeignKey(e => e.NotificationRecipientId).OnDelete(DeleteBehavior.Restrict);
    }
}
