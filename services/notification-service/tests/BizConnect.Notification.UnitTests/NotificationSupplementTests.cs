using BizConnect.Notification.Domain;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using Xunit;

namespace BizConnect.Notification.UnitTests;

// Bổ sung Report 5: các Function chưa có ca unit (FN-057-02, FN-059-01).
public class NotificationSupplementTests
{
    private static NotificationRecipient Recipient(RecipientStatus status, DateTimeOffset createdAt, DateTimeOffset? readAt) => new()
    {
        NotificationRecipientId = Guid.NewGuid(),
        NotificationId = Guid.NewGuid(),
        AccountId = Guid.NewGuid(),
        InAppStatus = status,
        CreatedAt = createdAt,
        ReadAt = readAt
    };

    [Fact(DisplayName = "FN-057-02-TC02: Đánh dấu đã đọc có ReadAt sau thời điểm nhận")]
    public void FN057_02_TC02_NotificationRecipient_ReadWithReadAt_Passes()
    {
        var now = DateTimeOffset.UtcNow;

        var ex = Record.Exception(() => NotificationRules.Validate(Recipient(RecipientStatus.READ, now, now.AddMinutes(2))));
        Assert.Null(ex);
    }

    [Fact(DisplayName = "FN-057-02-TC03: Thông báo UNREAD nhưng có ReadAt hoặc ReadAt trước lúc nhận")]
    public void FN057_02_TC03_NotificationRecipient_InconsistentReadState_Throws()
    {
        var now = DateTimeOffset.UtcNow;

        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Recipient(RecipientStatus.UNREAD, now, now.AddMinutes(1))));
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Recipient(RecipientStatus.READ, now, now.AddMinutes(-1))));
    }

    [Fact(DisplayName = "FN-059-01-TC02: Tạo phiên bản email mới chưa kích hoạt")]
    public void FN059_01_TC02_TemplateVersion_NewInactiveVersion_Passes()
    {
        var now = DateTimeOffset.UtcNow;
        var version = new NotificationTemplateVersion
        {
            TemplateVersionId = Guid.NewGuid(),
            NotificationTemplateId = Guid.NewGuid(),
            Channel = NotificationChannel.EMAIL,
            VersionNo = 3,
            SubjectTemplate = "Nhắc gia hạn hội viên",
            BodyTemplate = "<p>Kỳ hội viên của bạn sắp hết hạn.</p>",
            IsActive = false,
            ActivatedAt = null,
            CreatedAt = now
        };

        var ex = Record.Exception(() => NotificationRules.Validate(version));
        Assert.Null(ex);
    }

    [Fact(DisplayName = "FN-059-01-TC03: Phiên bản email số 0 hoặc nội dung rỗng")]
    public void FN059_01_TC03_TemplateVersion_InvalidNumberOrEmptyBody_Throws()
    {
        var now = DateTimeOffset.UtcNow;
        NotificationTemplateVersion Version(int no, string body) => new()
        {
            TemplateVersionId = Guid.NewGuid(),
            NotificationTemplateId = Guid.NewGuid(),
            Channel = NotificationChannel.EMAIL,
            VersionNo = no,
            BodyTemplate = body,
            CreatedAt = now
        };

        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Version(0, "<p>Nội dung</p>")));
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Version(1, "   ")));
    }

    // --- Bổ sung độ phủ nhánh ≥80% cho NotificationRules.Validate ---

    private static BizConnect.Notification.Domain.Entities.Notification NotificationOf(Action<BizConnect.Notification.Domain.Entities.Notification>? change = null)
    {
        var record = new BizConnect.Notification.Domain.Entities.Notification
        {
            NotificationId = Guid.NewGuid(),
            TopicCode = "MEMBERSHIP_RENEWAL",
            SourceService = "company-membership",
            Title = "Sắp hết hạn hội viên",
            Body = "Kỳ hội viên còn 7 ngày.",
            CreatedAt = DateTimeOffset.UtcNow
        };
        change?.Invoke(record);
        return record;
    }

    private static EmailConfiguration Email(Action<EmailConfiguration>? change = null)
    {
        var now = DateTimeOffset.UtcNow;
        var config = new EmailConfiguration
        {
            EmailConfigurationId = Guid.NewGuid(),
            SmtpHost = "smtp.example.com",
            SmtpPort = 587,
            SecurityMode = SmtpSecurityMode.STARTTLS,
            AuthType = EmailAuthType.NONE,
            FromEmail = "noreply@bizconnect.vn",
            FromDisplayName = "BizConnect",
            Status = CatalogStatus.INACTIVE,
            CreatedByAccountId = Guid.NewGuid(),
            Version = 1,
            CreatedAt = now,
            UpdatedAt = now
        };
        change?.Invoke(config);
        return config;
    }

    [Fact(DisplayName = "FN-057-01-TC08: Thông báo có timestamp lệch múi giờ hoặc mặc định")]
    public void FN057_01_TC08_NotificationRecord_NonUtcOrMinTimestamp_Throws()
    {
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(NotificationOf(r => r.CreatedAt = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)))));
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(NotificationOf(r => r.CreatedAt = DateTimeOffset.MinValue)));
    }

    [Fact(DisplayName = "FN-057-01-TC09: Mã topic sai định dạng hoặc tiêu đề quá 300 ký tự")]
    public void FN057_01_TC09_NotificationRecord_InvalidTopicOrTitle_Throws()
    {
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(NotificationOf(r => r.TopicCode = "membership-renewal")));
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(NotificationOf(r => r.Title = new string('T', 301))));
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(NotificationOf(r => r.Body = "Dòng 1\u0007chuông")));
        NotificationRules.Validate(NotificationOf(r => r.Title = new string('T', 300)));
    }

    [Fact(DisplayName = "FN-057-01-TC10: Kiểu dữ liệu không thuộc Notification")]
    public void FN057_01_TC10_NotificationRules_UnsupportedEntity_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() => NotificationRules.Validate(new object()));
        Assert.Contains("Unsupported", ex.Message);
    }

    [Fact(DisplayName = "FN-057-03-TC10: Thiết bị có LastSeenAt trước thời điểm đăng ký")]
    public void FN057_03_TC10_DeviceToken_LastSeenBeforeCreated_Throws()
    {
        var now = DateTimeOffset.UtcNow;
        var token = new DeviceToken
        {
            DeviceTokenId = Guid.NewGuid(),
            AccountId = Guid.NewGuid(),
            Platform = DevicePlatform.ANDROID,
            TokenHash = new byte[32],
            TokenCiphertext = new byte[29],
            CreatedAt = now,
            LastSeenAt = now.AddMinutes(-1)
        };
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(token));
    }

    [Fact(DisplayName = "FN-058-01-TC04: SMTP host có khoảng trắng hoặc reply-to sai email")]
    public void FN058_01_TC04_EmailConfiguration_InvalidHostOrReplyTo_Throws()
    {
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Email(c => c.SmtpHost = "smtp example.com")));
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Email(c => c.ReplyToEmail = "hotro-at-bizconnect")));
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Email(c => c.FromEmail = "BizConnect <noreply@bizconnect.vn>")));
        NotificationRules.Validate(Email(c => c.ReplyToEmail = "hotro@bizconnect.vn"));
    }

    [Fact(DisplayName = "FN-058-01-TC05: Credential mã hóa thiếu key version hoặc NONE kèm username")]
    public void FN058_01_TC05_EmailConfiguration_InconsistentCredential_Throws()
    {
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Email(c => { c.AuthType = EmailAuthType.APP_PASSWORD; c.Username = "u"; c.CredentialCiphertext = new byte[48]; })));
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Email(c => { c.CredentialCiphertext = new byte[10]; c.CredentialKeyVersion = "v1"; })));
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Email(c => c.Username = "noreply@bizconnect.vn")));
    }

    [Fact(DisplayName = "FN-058-01-TC06: Cấu hình ACTIVE không mặc định hoặc thiếu username")]
    public void FN058_01_TC06_EmailConfiguration_ActiveRules_Throws()
    {
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Email(c => c.Status = CatalogStatus.ACTIVE)));
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Email(c =>
        {
            c.Status = CatalogStatus.ACTIVE; c.IsDefault = true; c.AuthType = EmailAuthType.USER_PASSWORD;
            c.CredentialCiphertext = new byte[48]; c.CredentialKeyVersion = "v1";
        })));
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Email(c => { c.Version = -1; })));
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Email(c => { c.UpdatedAt = c.CreatedAt.AddMinutes(-1); })));
        NotificationRules.Validate(Email(c => { c.Status = CatalogStatus.ACTIVE; c.IsDefault = true; }));
    }

    [Fact(DisplayName = "FN-059-01-TC04: Mẫu thông báo hợp lệ và mã mẫu sai định dạng")]
    public void FN059_01_TC04_NotificationTemplate_CodeRules()
    {
        var template = new NotificationTemplate { NotificationTemplateId = Guid.NewGuid(), TopicCode = "EVENT_PUBLISHED", Code = "EVENT_PUBLISHED_EMAIL", Name = "Sự kiện mới" };
        NotificationRules.Validate(template);

        template.Code = "event published";
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(template));
        template.Code = "EVENT_PUBLISHED_EMAIL"; template.Name = new string('N', 151);
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(template));
    }

    [Fact(DisplayName = "FN-057-03-TC11: Tùy chọn nhận thông báo theo topic")]
    public void FN057_03_TC11_NotificationPreference_TopicRules()
    {
        var preference = new NotificationPreference { NotificationPreferenceId = Guid.NewGuid(), AccountId = Guid.NewGuid(), TopicCode = "B2B_MESSAGE", Channel = NotificationChannel.PUSH, IsEnabled = false };
        NotificationRules.Validate(preference);

        preference.TopicCode = "b2b message";
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(preference));
    }

    [Fact(DisplayName = "FN-058-02-TC02: Lượt gửi email kiểm tra hợp lệ")]
    public void FN058_02_TC02_DeliveryAttempt_Valid_Passes()
    {
        var now = DateTimeOffset.UtcNow;
        var attempt = new DeliveryAttempt
        {
            DeliveryAttemptId = Guid.NewGuid(),
            NotificationRecipientId = Guid.NewGuid(),
            Channel = NotificationChannel.EMAIL,
            AttemptNo = 1,
            Status = DeliveryStatus.DELIVERED,
            AttemptedAt = now,
            DeliveredAt = now.AddSeconds(3)
        };

        var ex = Record.Exception(() => NotificationRules.Validate(attempt));
        Assert.Null(ex);
    }

    [Fact(DisplayName = "FN-058-02-TC03: Lượt gửi số 0 hoặc giao trước lúc gửi")]
    public void FN058_02_TC03_DeliveryAttempt_InvalidAttempt_Throws()
    {
        var now = DateTimeOffset.UtcNow;
        DeliveryAttempt Attempt(int no, DateTimeOffset? delivered, string? error = null) => new()
        {
            DeliveryAttemptId = Guid.NewGuid(),
            NotificationRecipientId = Guid.NewGuid(),
            Channel = NotificationChannel.EMAIL,
            AttemptNo = no,
            Status = DeliveryStatus.FAILED,
            AttemptedAt = now,
            DeliveredAt = delivered,
            ErrorCode = error
        };

        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Attempt(0, null)));
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Attempt(1, now.AddSeconds(-1))));
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Attempt(1, null, new string('E', 101))));
    }

    [Fact(DisplayName = "FN-057-01-TC11: Sự kiện outbox phát sinh thông báo")]
    public void FN057_01_TC11_OutboxMessage_PayloadRules()
    {
        var now = DateTimeOffset.UtcNow;
        OutboxMessage Message(string payload, int version = 1, int retries = 0, DateTimeOffset? published = null) => new()
        {
            EventId = Guid.NewGuid(),
            EventType = "notification.created.v1",
            AggregateType = "Notification",
            AggregateId = Guid.NewGuid(),
            PayloadVersion = version,
            Payload = System.Text.Json.JsonDocument.Parse(payload),
            OccurredAt = now,
            PublishedAt = published,
            RetryCount = retries
        };

        NotificationRules.Validate(Message("{\"id\":1}", published: now.AddSeconds(1)));
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Message("[1,2]")));
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Message("{}", version: 0)));
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Message("{}", retries: -1)));
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Message("{}", published: now.AddSeconds(-1))));
    }

    [Fact(DisplayName = "FN-059-02-TC04: Trạng thái enum không hợp lệ trên phiên bản")]
    public void FN059_02_TC04_TemplateVersion_UndefinedEnum_Throws()
    {
        var version = new NotificationTemplateVersion
        {
            TemplateVersionId = Guid.NewGuid(),
            NotificationTemplateId = Guid.NewGuid(),
            Channel = (NotificationChannel)99,
            VersionNo = 1,
            BodyTemplate = "<p>Nội dung</p>",
            CreatedAt = DateTimeOffset.UtcNow
        };
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(version));
    }
}
