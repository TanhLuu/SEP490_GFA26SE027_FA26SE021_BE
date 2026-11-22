using static BizConnect.Notification.Infrastructure.Persistence.Configurations.NotificationConfigurationSupport;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NotificationRecord = BizConnect.Notification.Domain.Entities.Notification;

namespace BizConnect.Notification.Infrastructure.Persistence.Configurations;

public sealed class NotificationRecipientConfiguration : IEntityTypeConfiguration<NotificationRecipient>
{
    public void Configure(EntityTypeBuilder<NotificationRecipient> builder)
    {
        builder.ToTable("notification_recipient");
        builder.HasKey(nameof(NotificationRecipient.NotificationRecipientId));
        builder.Property<Guid>(nameof(NotificationRecipient.NotificationRecipientId)).ValueGeneratedNever();
        Enum<NotificationRecipient, RecipientStatus>(builder, "InAppStatus", "in_app_status");
        builder.Property(e => e.AccountId).IsRequired();
        Check(builder, "read_time", "(read_at IS NULL OR read_at >= created_at) AND (in_app_status <> 'UNREAD' OR read_at IS NULL)");
        builder.HasIndex(e => new { e.NotificationId, e.AccountId }).IsUnique();
        builder.HasIndex(e => new { e.AccountId, e.InAppStatus });
        builder.HasOne<NotificationRecord>().WithMany().HasForeignKey(e => e.NotificationId).OnDelete(DeleteBehavior.Restrict);
    }
}
