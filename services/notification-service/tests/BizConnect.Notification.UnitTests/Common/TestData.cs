using BizConnect.Notification.Application.Features.EmailConfigurations;
using BizConnect.Notification.Application.Features.EmailDeliveries;
using BizConnect.Notification.Application.Features.EmailTemplates;
using BizConnect.Notification.Application.Features.InAppNotifications;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;

namespace BizConnect.Notification.UnitTests.Common;

/// <summary>Valid sample data; each test changes only the field it is about.</summary>
public static class TestData
{
    public static readonly DateTimeOffset T0 = new(2026, 11, 1, 3, 0, 0, TimeSpan.Zero);
    public const string Producer = "company-membership-service";

    public static InAppNotificationRequest InApp(params Guid[] recipients) => new(Guid.NewGuid(), InAppTopics.MembershipActivated,
        Guid.NewGuid(), "Hội viên được kích hoạt", "Doanh nghiệp của bạn đã trở thành hội viên.", "MEMBERSHIP", Guid.NewGuid(),
        recipients.Length == 0 ? [Guid.NewGuid()] : recipients);

    public static InAppNotificationView View(Guid id, DateTimeOffset createdAt, DateTimeOffset? readAt = null) =>
        new(id, InAppTopics.MembershipActivated, Guid.NewGuid(), "Tiêu đề", "Nội dung", null, null, createdAt, readAt);

    /// <summary>A complete, active platform SMTP configuration as it is stored.</summary>
    public static EmailConfiguration Configuration(CatalogStatus status = CatalogStatus.ACTIVE) => new()
    {
        EmailConfigurationId = Guid.NewGuid(), SmtpHost = "smtp.bizconnect.vn", SmtpPort = 587, SecurityMode = SmtpSecurityMode.STARTTLS,
        AuthType = EmailAuthType.APP_PASSWORD, Username = "noreply@bizconnect.vn", CredentialCiphertext = new byte[48], CredentialKeyVersion = "k1",
        FromEmail = "noreply@bizconnect.vn", FromDisplayName = "BizConnect", Status = status, IsDefault = status == CatalogStatus.ACTIVE,
        CreatedByAccountId = Guid.NewGuid(), CreatedAt = T0, UpdatedAt = T0, Version = 1
    };

    public static SaveEmailConfiguration SaveRequest(long? version = null, string? credential = "app-password-123") => new(null, version,
        "smtp.bizconnect.vn", 587, SmtpSecurityMode.STARTTLS, EmailAuthType.APP_PASSWORD, "noreply@bizconnect.vn", credential,
        "noreply@bizconnect.vn", "BizConnect", null);

    public const string ResetSubject = "Đặt lại mật khẩu";
    public const string ResetBody = "<p>Xin chào {{displayName}}</p><p>Mã: {{code}}</p><p><a href=\"{{actionUrl}}\">Đặt lại mật khẩu</a> trước {{expiresAt}}</p>";

    public static NotificationTemplate Template(string code = "PASSWORD_RESET_EMAIL", CatalogStatus status = CatalogStatus.ACTIVE) => new()
    {
        NotificationTemplateId = Guid.NewGuid(), TopicCode = "PASSWORD_RESET", Code = code, Name = "Đặt lại mật khẩu", Status = status
    };

    public static NotificationTemplateVersion Version(NotificationTemplate template, int number, bool active = false,
        string subject = ResetSubject, string body = ResetBody) => new()
    {
        TemplateVersionId = Guid.NewGuid(), NotificationTemplateId = template.NotificationTemplateId, VersionNo = number,
        Channel = NotificationChannel.EMAIL, SubjectTemplate = subject, BodyTemplate = body, CreatedAt = T0,
        IsActive = active, ActivatedAt = active ? T0 : null
    };

    public static ActiveEmailTemplate ActiveReset() => new("PASSWORD_RESET", Guid.NewGuid(), Guid.NewGuid(), "PASSWORD_RESET_EMAIL", ResetSubject, ResetBody);

    public static EmailDeliveryRequest Delivery(params EmailVariable[] variables) => new(Guid.NewGuid(), "PASSWORD_RESET", Guid.NewGuid(),
        "an.nguyen@example.com", "Nguyễn An",
        variables.Length == 0
            ? [new("displayName", "Nguyễn An"), new("code", "123456"), new("actionUrl", "https://app.bizconnect.vn/reset?code=123456"), new("expiresAt", "10:00 02/11/2026")]
            : variables,
        Guid.NewGuid());
}
