using System.Text.Json;
using BizConnect.Notification.Domain;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using Xunit;

namespace BizConnect.Notification.UnitTests;

public sealed class NotificationPolicyTests
{
    [Fact]
    public void Approved_fields_validate_boundaries_statuses_times_and_secret_envelopes()
    {
        foreach (var port in new[] { 1, 65535 })
        { var email = Email(); email.SmtpPort = port; NotificationRules.Validate(email); }
        foreach (var invalid in new Action<EmailConfiguration>[]
        {
            e => e.SmtpPort = 0, e => e.SmtpPort = 65536, e => e.SmtpHost = " ",
            e => e.SmtpHost = new string('x', 256), e => e.FromEmail = "invalid",
            e => e.FromDisplayName = new string('x', 151), e => e.SecurityMode = (SmtpSecurityMode)99,
            e => e.AuthType = (EmailAuthType)99, e => e.Version = -1, e => e.CreatedByAccountId = Guid.Empty,
            e => e.CreatedAt = e.CreatedAt.ToOffset(TimeSpan.FromHours(7)), e => e.UpdatedAt = e.CreatedAt.AddMinutes(-1),
            e => e.CredentialKeyVersion = "external-v1", e => e.CredentialCiphertext = new byte[29],
            e => { e.AuthType = EmailAuthType.APP_PASSWORD; e.Status = CatalogStatus.ACTIVE; e.IsDefault = true; },
            e => { e.Status = CatalogStatus.ACTIVE; e.IsDefault = false; }
        })
        { var email = Email(); invalid(email); Assert.Throws<ArgumentException>(() => NotificationRules.Validate(email)); }
        var authenticated = Email();
        authenticated.AuthType = EmailAuthType.APP_PASSWORD;
        authenticated.Username = "test@example.invalid";
        authenticated.CredentialCiphertext = new byte[29];
        authenticated.CredentialKeyVersion = "external-v1";
        authenticated.Status = CatalogStatus.ACTIVE; authenticated.IsDefault = true;
        NotificationRules.Validate(authenticated);
        // Bytes here are synthetic test envelope data, not a claim that Phase 1 implements encryption.
        var json = JsonSerializer.Serialize(authenticated);
        Assert.DoesNotContain("CredentialCiphertext", json);
        Assert.DoesNotContain("external-v1", json);
        var version = new NotificationTemplateVersion { TemplateVersionId = Guid.NewGuid(), NotificationTemplateId = Guid.NewGuid(),
            VersionNo = 1, Channel = NotificationChannel.EMAIL, Locale = "vi-VN", BodyTemplate = "Seed data", CreatedAt = DateTimeOffset.UtcNow };
        NotificationRules.Validate(version);
        version.Locale = "bad_locale"; Assert.Throws<ArgumentException>(() => NotificationRules.Validate(version));
        version.Locale = "vi-VN"; version.VersionNo = 0; Assert.Throws<ArgumentException>(() => NotificationRules.Validate(version));
        version.VersionNo = 1; version.Channel = (NotificationChannel)99; Assert.Throws<ArgumentException>(() => NotificationRules.Validate(version));
        var provider = new NotificationProvider { NotificationProviderId = Guid.NewGuid(), ProviderCode = "SMTP", Name = "Metadata", Channel = NotificationChannel.IN_APP };
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(provider));
        var schedule = new NotificationSchedule { NotificationScheduleId = Guid.NewGuid(), TopicCode = "NOTICE", SourceObjectType = "External",
            SourceObjectId = Guid.NewGuid(), CreatedAt = DateTimeOffset.UtcNow, ScheduledAt = DateTimeOffset.UtcNow.AddMinutes(-1) };
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(schedule));
        var inbox = new InboxMessage { EventId = Guid.NewGuid(), EventType = "Notice", ProducerService = "External", PayloadVersion = 1,
            Payload = JsonDocument.Parse("[]"), OccurredAt = DateTimeOffset.UtcNow, ReceivedAt = DateTimeOffset.UtcNow };
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(inbox));
        inbox.Payload = JsonDocument.Parse("{}"); NotificationRules.Validate(inbox);
        inbox.RetryCount = -1; Assert.Throws<ArgumentException>(() => NotificationRules.Validate(inbox));
        var device = new DeviceToken { DeviceTokenId = Guid.NewGuid(), AccountId = Guid.NewGuid(), TokenCiphertext = new byte[29], TokenHash = new byte[32],
            CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-1), LastSeenAt = DateTimeOffset.UtcNow };
        NotificationRules.Validate(device);
        Assert.DoesNotContain("TokenCiphertext", JsonSerializer.Serialize(device));
        Assert.DoesNotContain("TokenHash", JsonSerializer.Serialize(device));
        device.TokenHash = new byte[31]; Assert.Throws<ArgumentException>(() => NotificationRules.Validate(device));
    }
    private static EmailConfiguration Email() => new()
    {
        EmailConfigurationId = Guid.NewGuid(), NotificationProviderId = Guid.NewGuid(), SmtpHost = "mail.example.invalid", SmtpPort = 2526,
        FromEmail = "sender@example.invalid", FromDisplayName = "Test", CreatedByAccountId = Guid.NewGuid(),
        CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-1), UpdatedAt = DateTimeOffset.UtcNow
    };
}
