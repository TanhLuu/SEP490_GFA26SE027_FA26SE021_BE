using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NotificationRecord = BizConnect.Notification.Domain.Entities.Notification;

namespace BizConnect.Notification.Infrastructure.Persistence;

/// <summary>Approved Database_Service Final baseline: thirteen tables; all foreign keys stay inside notification_db.</summary>
internal static class NotificationModel
{
    public static void Configure(ModelBuilder model)
    {
        var topic = Table<NotificationTopic>(model, "notification_topic", nameof(NotificationTopic.NotificationTopicId));
        Text(topic, "Code", 120); Text(topic, "Name", 150);
        Enum<NotificationTopic, CatalogStatus>(topic, "Status", "status");
        topic.HasIndex(e => e.Code).IsUnique();

        var template = Table<NotificationTemplate>(model, "notification_template", nameof(NotificationTemplate.NotificationTemplateId));
        Text(template, "Code", 120); Text(template, "Name", 150);
        Enum<NotificationTemplate, CatalogStatus>(template, "Status", "status");
        template.HasIndex(e => e.Code).IsUnique();
        template.HasOne<NotificationTopic>().WithMany().HasForeignKey(e => e.NotificationTopicId).OnDelete(DeleteBehavior.Restrict);

        var version = Table<NotificationTemplateVersion>(model, "notification_template_version", nameof(NotificationTemplateVersion.TemplateVersionId));
        version.Property(e => e.SubjectTemplate).HasColumnType("text");
        version.Property(e => e.BodyTemplate).HasColumnType("text").IsRequired();
        Check(version, "body", "length(btrim(body_template)) > 0");
        Text(version, "Locale", 20); Enum<NotificationTemplateVersion, NotificationChannel>(version, "Channel", "channel");
        Check(version, "version", "version_no > 0");
        Check(version, "locale", "locale ~ '^[a-zA-Z]{2,3}(-[a-zA-Z0-9]{2,8})*$'");
        version.HasIndex(e => new { e.NotificationTemplateId, e.VersionNo, e.Channel, e.Locale }).IsUnique();
        version.HasIndex(e => new { e.NotificationTemplateId, e.Channel, e.Locale }).IsUnique()
            .HasFilter("is_active = TRUE").HasDatabaseName("ux_template_version_active");
        Check(version, "activation", "(NOT is_active OR activated_at IS NOT NULL) AND (activated_at IS NULL OR activated_at >= created_at)");
        version.ToTable(t => t.HasTrigger("tr_template_version_history"));
        version.HasOne<NotificationTemplate>().WithMany().HasForeignKey(e => e.NotificationTemplateId).OnDelete(DeleteBehavior.Restrict);

        var notification = Table<NotificationRecord>(model, "notification", nameof(NotificationRecord.NotificationId));
        Text(notification, "SourceService", 100); Text(notification, "TemplateCode", 120, false);
        Text(notification, "Title", 300, false); Text(notification, "SourceObjectType", 80, false);
        notification.Property(e => e.Body).HasColumnType("text");
        notification.HasIndex(e => new { e.TenantId, e.CreatedAt });
        notification.HasIndex(e => new { e.SourceService, e.SourceEventId }).HasFilter("source_event_id IS NOT NULL");
        notification.HasOne<NotificationTopic>().WithMany().HasForeignKey(e => e.NotificationTopicId).OnDelete(DeleteBehavior.Restrict);

        var recipient = Table<NotificationRecipient>(model, "notification_recipient", nameof(NotificationRecipient.NotificationRecipientId));
        Enum<NotificationRecipient, RecipientStatus>(recipient, "InAppStatus", "in_app_status");
        recipient.Property(e => e.AccountId).IsRequired(false);
        recipient.HasIndex(e => e.NotificationId).IsUnique().HasFilter("account_id IS NULL");
        Check(recipient, "read_time", "(read_at IS NULL OR read_at >= created_at) AND (in_app_status <> 'UNREAD' OR read_at IS NULL)");
        recipient.HasIndex(e => new { e.NotificationId, e.AccountId }).IsUnique();
        recipient.HasIndex(e => new { e.AccountId, e.InAppStatus });
        recipient.HasOne<NotificationRecord>().WithMany().HasForeignKey(e => e.NotificationId).OnDelete(DeleteBehavior.Restrict);

        var preference = Table<NotificationPreference>(model, "notification_preference", nameof(NotificationPreference.NotificationPreferenceId));
        Enum<NotificationPreference, NotificationChannel>(preference, "Channel", "channel");
        preference.HasIndex(e => new { e.AccountId, e.NotificationTopicId, e.Channel }).IsUnique();
        preference.HasOne<NotificationTopic>().WithMany().HasForeignKey(e => e.NotificationTopicId).OnDelete(DeleteBehavior.Restrict);

        var device = Table<DeviceToken>(model, "device_token", nameof(DeviceToken.DeviceTokenId));
        Enum<DeviceToken, DevicePlatform>(device, "Platform", "platform");
        Enum<DeviceToken, DeviceTokenStatus>(device, "Status", "status");
        device.Property(e => e.TokenCiphertext).HasColumnType("bytea").IsRequired();
        device.Property(e => e.TokenHash).HasColumnType("bytea").IsRequired();
        Check(device, "secret_storage", "octet_length(token_hash) = 32 AND octet_length(token_ciphertext) >= 29");
        Check(device, "time", "last_seen_at >= created_at");
        device.HasIndex(e => e.TokenHash).IsUnique(); device.HasIndex(e => new { e.AccountId, e.Status });

        var provider = Table<NotificationProvider>(model, "notification_provider", nameof(NotificationProvider.NotificationProviderId));
        Text(provider, "ProviderCode", 80); Text(provider, "Name", 150);
        Enum<NotificationProvider, NotificationChannel>(provider, "Channel", "channel");
        Check(provider, "delivery_channel", "channel IN ('EMAIL','PUSH')");
        Enum<NotificationProvider, CatalogStatus>(provider, "Status", "status");
        provider.HasIndex(e => e.ProviderCode).IsUnique();
        provider.ToTable(t => t.HasTrigger("tr_provider_email_channel"));

        var email = Table<EmailConfiguration>(model, "email_configuration", nameof(EmailConfiguration.EmailConfigurationId));
        Text(email, "SmtpHost", 255); Text(email, "Username", 320, false); Text(email, "CredentialKeyVersion", 50, false);
        Text(email, "FromEmail", 320); Text(email, "FromDisplayName", 150); Text(email, "ReplyToEmail", 320, false);
        Enum<EmailConfiguration, SmtpSecurityMode>(email, "SecurityMode", "security_mode");
        Enum<EmailConfiguration, EmailAuthType>(email, "AuthType", "auth_type", 30);
        Enum<EmailConfiguration, CatalogStatus>(email, "Status", "status");
        email.Property(e => e.CredentialCiphertext).HasColumnType("bytea");
        email.Property(e => e.Version).IsConcurrencyToken().HasDefaultValue(0L);
        Check(email, "port", "smtp_port BETWEEN 1 AND 65535");
        Check(email, "version_time", "version >= 0 AND updated_at >= created_at");
        Check(email, "credential", "(credential_ciphertext IS NULL AND credential_key_version IS NULL) OR (credential_ciphertext IS NOT NULL AND octet_length(credential_ciphertext) >= 29 AND credential_key_version IS NOT NULL)");
        Check(email, "auth", "auth_type <> 'NONE' OR (username IS NULL AND credential_ciphertext IS NULL)");
        Check(email, "active", "status <> 'ACTIVE' OR (is_default AND (auth_type = 'NONE' OR (username IS NOT NULL AND credential_ciphertext IS NOT NULL)))");
        // A constant predicate on status reserves one Platform sender, without adding any Tenant config column.
        email.HasIndex(e => e.Status).IsUnique().HasFilter("status = 'ACTIVE'").HasDatabaseName("ux_email_configuration_one_active");
        email.HasIndex(e => new { e.Status, e.IsDefault });
        email.HasOne<NotificationProvider>().WithMany().HasForeignKey(e => e.NotificationProviderId).OnDelete(DeleteBehavior.Restrict);
        email.ToTable(t => t.HasTrigger("tr_email_provider_channel"));

        var attempt = Table<DeliveryAttempt>(model, "delivery_attempt", nameof(DeliveryAttempt.DeliveryAttemptId));
        Enum<DeliveryAttempt, NotificationChannel>(attempt, "Channel", "channel"); Enum<DeliveryAttempt, DeliveryStatus>(attempt, "Status", "status");
        Text(attempt, "ProviderMessageId", 180, false); Text(attempt, "ErrorCode", 100, false);
        Check(attempt, "sequence_time", "attempt_no > 0 AND (delivered_at IS NULL OR delivered_at >= attempted_at)");
        Check(attempt, "provider", "(channel = 'IN_APP' AND notification_provider_id IS NULL) OR (channel IN ('EMAIL','PUSH') AND notification_provider_id IS NOT NULL)");
        attempt.HasIndex(e => new { e.NotificationRecipientId, e.Channel, e.AttemptNo }).IsUnique();
        attempt.HasIndex(e => new { e.Status, e.AttemptedAt });
        attempt.HasOne<NotificationRecipient>().WithMany().HasForeignKey(e => e.NotificationRecipientId).OnDelete(DeleteBehavior.Restrict);
        attempt.HasOne<NotificationProvider>().WithMany().HasForeignKey(e => e.NotificationProviderId).OnDelete(DeleteBehavior.Restrict);

        var schedule = Table<NotificationSchedule>(model, "notification_schedule", nameof(NotificationSchedule.NotificationScheduleId));
        Text(schedule, "TopicCode", 120); Text(schedule, "SourceObjectType", 80);
        Enum<NotificationSchedule, ScheduleStatus>(schedule, "Status", "status");
        Check(schedule, "time", "scheduled_at >= created_at"); schedule.HasIndex(e => new { e.Status, e.ScheduledAt });

        var inbox = Table<InboxMessage>(model, "inbox_message", nameof(InboxMessage.EventId));
        Text(inbox, "EventType", 150); Text(inbox, "ProducerService", 100); Text(inbox, "AggregateType", 100, false);
        inbox.Property(e => e.Payload).HasColumnType("jsonb").IsRequired(); inbox.Property(e => e.LastError).HasColumnType("text");
        Enum<InboxMessage, InboxStatus>(inbox, "Status", "status");
        Check(inbox, "payload", "payload_version > 0 AND retry_count >= 0 AND jsonb_typeof(payload) = 'object'");
        Check(inbox, "time", "processed_at IS NULL OR processed_at >= received_at"); inbox.HasIndex(e => new { e.Status, e.ReceivedAt });

        var outbox = Table<OutboxMessage>(model, "outbox_message", nameof(OutboxMessage.EventId));
        Text(outbox, "EventType", 150); Text(outbox, "AggregateType", 100, false);
        outbox.Property(e => e.Payload).HasColumnType("jsonb").IsRequired(); outbox.Property(e => e.LastError).HasColumnType("text");
        Enum<OutboxMessage, OutboxStatus>(outbox, "Status", "status");
        Check(outbox, "payload", "payload_version > 0 AND retry_count >= 0 AND jsonb_typeof(payload) = 'object'");
        Check(outbox, "time", "published_at IS NULL OR published_at >= occurred_at"); outbox.HasIndex(e => new { e.Status, e.OccurredAt });
    }
    private static EntityTypeBuilder<T> Table<T>(ModelBuilder model, string table, string key) where T : class
    { var builder = model.Entity<T>(); builder.ToTable(table); builder.HasKey(key); builder.Property<Guid>(key).ValueGeneratedNever(); return builder; }
    private static void Text<T>(EntityTypeBuilder<T> builder, string property, int max, bool required = true) where T : class
    { builder.Property<string>(property).HasMaxLength(max).IsRequired(required); if (required) Check(builder, property.ToLowerInvariant() + "_text", $"length(btrim({Snake(property)})) > 0"); }
    private static void Enum<T, TEnum>(EntityTypeBuilder<T> builder, string property, string column, int max = 20) where T : class where TEnum : struct, Enum
    { builder.Property<TEnum>(property).HasConversion<string>().HasMaxLength(max); Check(builder, column, column + " IN (" + string.Join(',', System.Enum.GetNames<TEnum>().Select(v => "'" + v + "'")) + ")"); }
    private static void Check<T>(EntityTypeBuilder<T> builder, string suffix, string sql) where T : class
    { builder.ToTable(t => t.HasCheckConstraint("ck_" + builder.Metadata.GetTableName() + "_" + suffix, sql)); }
    internal static string Snake(string name) => System.Text.RegularExpressions.Regex.Replace(name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant();
}
