using static BizConnect.Notification.Infrastructure.Persistence.Configurations.NotificationConfigurationSupport;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NotificationRecord = BizConnect.Notification.Domain.Entities.Notification;

namespace BizConnect.Notification.Infrastructure.Persistence.Configurations;

public sealed class DeviceTokenConfiguration : IEntityTypeConfiguration<DeviceToken>
{
    public void Configure(EntityTypeBuilder<DeviceToken> builder)
    {
        builder.ToTable("device_token");
        builder.HasKey(nameof(DeviceToken.DeviceTokenId));
        builder.Property<Guid>(nameof(DeviceToken.DeviceTokenId)).ValueGeneratedNever();
        Enum<DeviceToken, DevicePlatform>(builder, "Platform", "platform");
        Enum<DeviceToken, DeviceTokenStatus>(builder, "Status", "status");
        builder.Property(e => e.TokenCiphertext).HasColumnType("bytea").IsRequired();
        builder.Property(e => e.TokenHash).HasColumnType("bytea").IsRequired();
        Check(builder, "secret_storage", "octet_length(token_hash) = 32 AND octet_length(token_ciphertext) >= 29");
        Check(builder, "time", "last_seen_at >= created_at");
        builder.HasIndex(e => e.TokenHash).IsUnique();
        builder.HasIndex(e => new { e.AccountId, e.Status });
    }
}
