using static BizConnect.Notification.Infrastructure.Persistence.Configurations.NotificationConfigurationSupport;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NotificationRecord = BizConnect.Notification.Domain.Entities.Notification;

namespace BizConnect.Notification.Infrastructure.Persistence.Configurations;

public sealed class EmailConfigurationConfiguration : IEntityTypeConfiguration<EmailConfiguration>
{
    public void Configure(EntityTypeBuilder<EmailConfiguration> builder)
    {
        builder.ToTable("email_configuration");
        builder.HasKey(nameof(EmailConfiguration.EmailConfigurationId));
        builder.Property<Guid>(nameof(EmailConfiguration.EmailConfigurationId)).ValueGeneratedNever();
        Text(builder, "SmtpHost", 255);
        Text(builder, "Username", 320, false);
        Text(builder, "CredentialKeyVersion", 50, false);
        Text(builder, "FromEmail", 320);
        Text(builder, "FromDisplayName", 150);
        Text(builder, "ReplyToEmail", 320, false);
        Enum<EmailConfiguration, SmtpSecurityMode>(builder, "SecurityMode", "security_mode");
        Enum<EmailConfiguration, EmailAuthType>(builder, "AuthType", "auth_type", 30);
        Enum<EmailConfiguration, CatalogStatus>(builder, "Status", "status");
        builder.Property(e => e.CredentialCiphertext).HasColumnType("bytea");
        builder.Property(e => e.Version).IsConcurrencyToken().HasDefaultValue(0L);
        Check(builder, "port", "smtp_port BETWEEN 1 AND 65535");
        Check(builder, "version_time", "version >= 0 AND updated_at >= created_at");
        Check(builder, "credential", "(credential_ciphertext IS NULL AND credential_key_version IS NULL) OR (credential_ciphertext IS NOT NULL AND octet_length(credential_ciphertext) >= 29 AND credential_key_version IS NOT NULL)");
        Check(builder, "auth", "auth_type <> 'NONE' OR (username IS NULL AND credential_ciphertext IS NULL)");
        Check(builder, "active", "status <> 'ACTIVE' OR (is_default AND (auth_type = 'NONE' OR (username IS NOT NULL AND credential_ciphertext IS NOT NULL)))");
        // A constant predicate on status reserves one Platform sender, without adding any Tenant config column.
        builder.HasIndex(e => e.Status).IsUnique().HasFilter("status = 'ACTIVE'").HasDatabaseName("ux_email_configuration_one_active");
        builder.HasIndex(e => new { e.Status, e.IsDefault });
    }
}
