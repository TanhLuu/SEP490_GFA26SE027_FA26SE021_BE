using System.Net.Mail;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using NotificationRecord = BizConnect.Notification.Domain.Entities.Notification;

namespace BizConnect.Notification.Domain;

/// <summary>Validation at the persistence boundary; no transport, rendering or business-source state is evaluated here.</summary>
public static class NotificationRules
{
    public static void Validate(object entity)
    {
        foreach (var property in entity.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            var value = property.GetValue(entity);
            if (value is Guid id && id == Guid.Empty) Invalid(property.Name);
            if (value is DateTimeOffset time && (time.Offset != TimeSpan.Zero || time == DateTimeOffset.MinValue)) Invalid(property.Name);
            if (value is Enum enumeration && !Enum.IsDefined(enumeration.GetType(), enumeration)) Invalid(property.Name);
        }
        switch (entity)
        {
            case NotificationTopic e: Code(e.Code, 120); Text(e.Name, 150); break;
            case NotificationTemplate e: Code(e.Code, 120); Text(e.Name, 150); break;
            case NotificationTemplateVersion e:
                if (e.VersionNo < 1) Invalid(nameof(e.VersionNo));
                if (e.IsActive && e.ActivatedAt is null || e.ActivatedAt < e.CreatedAt) Invalid(nameof(e.ActivatedAt));
                Text(e.Locale, 20);
                if (!Regex.IsMatch(e.Locale, "^[a-zA-Z]{2,3}(-[a-zA-Z0-9]{2,8})*$")) Invalid(nameof(e.Locale));
                Text(e.BodyTemplate); Optional(e.SubjectTemplate); break;
            case NotificationRecord e:
                Text(e.SourceService, 100); Optional(e.TemplateCode, 120); Optional(e.Title, 300);
                Optional(e.SourceObjectType, 80); Optional(e.Body); break;
            case NotificationRecipient e:
                if (e.ReadAt < e.CreatedAt || e.InAppStatus == RecipientStatus.UNREAD && e.ReadAt is not null) Invalid(nameof(e.ReadAt));
                break;
            case NotificationPreference: break;
            case DeviceToken e:
                if (e.TokenHash.Length != 32 || e.TokenCiphertext.Length < 29 || e.LastSeenAt < e.CreatedAt) Invalid("DeviceToken");
                break;
            case NotificationProvider e:
                Code(e.ProviderCode, 80); Text(e.Name, 150);
                if (e.Channel == NotificationChannel.IN_APP) Invalid(nameof(e.Channel)); break;
            case EmailConfiguration e:
                ValidateEmail(e); break;
            case DeliveryAttempt e:
                if (e.AttemptNo < 1 || e.DeliveredAt < e.AttemptedAt) Invalid("DeliveryAttempt");
                if ((e.Channel == NotificationChannel.IN_APP) != (e.NotificationProviderId is null)) Invalid(nameof(e.NotificationProviderId));
                Optional(e.ProviderMessageId, 180); Optional(e.ErrorCode, 100); break;
            case NotificationSchedule e:
                Code(e.TopicCode, 120); Text(e.SourceObjectType, 80);
                if (e.ScheduledAt < e.CreatedAt) Invalid(nameof(e.ScheduledAt)); break;
            case InboxMessage e:
                Text(e.EventType, 150); Text(e.ProducerService, 100); Optional(e.AggregateType, 100); Optional(e.LastError);
                Message(e.Payload, e.PayloadVersion, e.RetryCount); if (e.ProcessedAt < e.ReceivedAt) Invalid(nameof(e.ProcessedAt)); break;
            case OutboxMessage e:
                Text(e.EventType, 150); Optional(e.AggregateType, 100); Optional(e.LastError);
                Message(e.Payload, e.PayloadVersion, e.RetryCount); if (e.PublishedAt < e.OccurredAt) Invalid(nameof(e.PublishedAt)); break;
            default: throw new ArgumentException("Unsupported Notification entity.");
        }
    }
    private static void ValidateEmail(EmailConfiguration e)
    {
        Text(e.SmtpHost, 255); Text(e.FromDisplayName, 150); Email(e.FromEmail); Optional(e.Username, 320);
        if (e.SmtpHost.Any(char.IsWhiteSpace) || e.SmtpPort is < 1 or > 65535 || e.Version < 0 || e.UpdatedAt < e.CreatedAt) Invalid("EmailConfiguration");
        if (e.ReplyToEmail is not null) Email(e.ReplyToEmail);
        Optional(e.CredentialKeyVersion, 50);
        if ((e.CredentialCiphertext is null) != (e.CredentialKeyVersion is null) || e.CredentialCiphertext is { Length: < 29 }) Invalid("CredentialEnvelope");
        if (e.AuthType == EmailAuthType.NONE && (e.Username is not null || e.CredentialCiphertext is not null)) Invalid("Authentication");
        if (e.Status == CatalogStatus.ACTIVE && (!e.IsDefault || e.AuthType != EmailAuthType.NONE &&
            (e.Username is null || e.CredentialCiphertext is null))) Invalid("ActiveConfiguration");
    }
    private static void Message(JsonDocument? payload, int version, int retries)
    { if (payload?.RootElement.ValueKind != JsonValueKind.Object || version < 1 || retries < 0) Invalid("Message"); }
    private static void Code(string value, int max)
    { Text(value, max); if (!Regex.IsMatch(value, "^[A-Z][A-Z0-9_]*$")) Invalid("Code"); }
    private static void Email(string value)
    { Text(value, 320); if (!MailAddress.TryCreate(value, out var parsed) || parsed.Address != value) Invalid("Email"); }
    private static void Text(string? value, int max = int.MaxValue)
    { if (string.IsNullOrWhiteSpace(value) || value.Length > max || value.Any(c => char.IsControl(c) && c is not '\r' and not '\n' and not '\t')) Invalid("Text"); }
    private static void Optional(string? value, int max = int.MaxValue) { if (value is not null) Text(value, max); }
    private static void Invalid(string field) => throw new ArgumentException($"Invalid Notification field: {field}.");
}
