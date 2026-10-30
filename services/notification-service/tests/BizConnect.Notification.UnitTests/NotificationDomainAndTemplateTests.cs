using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.Push;
using BizConnect.Notification.Domain;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using Xunit;
using NotificationRecord = BizConnect.Notification.Domain.Entities.Notification;

namespace BizConnect.Notification.UnitTests;

public class NotificationDomainAndTemplateTests
{
    [Fact(DisplayName = "FN-057-01-TC01: Guid rỗng hoặc timestamp không phải UTC")]
    public void FN057_01_TC01_NotificationRecord_EmptyGuidOrNonUtc_ThrowsException()
    {
        var now = DateTimeOffset.UtcNow;
        var record = new NotificationRecord
        {
            NotificationId = Guid.Empty, // Sai: Guid rỗng
            TopicCode = "SYSTEM_TEST",
            SourceService = "unit",
            Title = "Thông báo thử",
            CreatedAt = now
        };

        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(record));
    }

    [Fact(DisplayName = "FN-057-01-TC02: NotificationRecord hợp lệ")]
    public void FN057_01_TC02_NotificationRecord_Valid_PassesValidation()
    {
        var now = DateTimeOffset.UtcNow;
        var record = new NotificationRecord
        {
            NotificationId = Guid.NewGuid(),
            TopicCode = "SYSTEM_TEST",
            SourceService = "unit",
            Title = "Thông báo thử nghiệm hợp lệ",
            CreatedAt = now
        };

        // Assert: Không ném ArgumentException
        NotificationRules.Validate(record);
    }

    [Fact(DisplayName = "FN-057-03-TC01: DeviceToken thiếu ciphertext/hash đúng định dạng")]
    public void FN057_03_TC01_DeviceToken_InvalidHashLength_ThrowsException()
    {
        var now = DateTimeOffset.UtcNow;
        var token = new DeviceToken
        {
            DeviceTokenId = Guid.NewGuid(),
            AccountId = Guid.NewGuid(),
            Platform = DevicePlatform.ANDROID,
            TokenHash = new byte[31], // Sai độ dài: 31 bytes thay vì 32
            TokenCiphertext = new byte[32],
            CreatedAt = now,
            LastSeenAt = now
        };

        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(token));
    }

    [Fact(DisplayName = "FN-057-03-TC02: InstallationId rỗng của thiết bị push")]
    public void FN057_03_TC02_MobilePush_EmptyInstallationId_ThrowsAdminFault()
    {
        var accountId = Guid.NewGuid();
        var req = new RegisterPushDeviceRequest(
            InstallationId: "", // Rỗng
            PreviousDeviceId: null
        );

        var ex = Assert.Throws<AdminFault>(() => MobilePushRules.Validate(accountId, req));
        Assert.Equal("INVALID_PUSH_DEVICE", ex.Code);
    }

    [Fact(DisplayName = "FN-058-01-TC01: SMTP port ngoài 1..65535 hoặc ACTIVE thiếu credentials")]
    public void FN058_01_TC01_EmailConfiguration_InvalidPort_ThrowsException()
    {
        var now = DateTimeOffset.UtcNow;
        var config = new EmailConfiguration
        {
            EmailConfigurationId = Guid.NewGuid(),
            SmtpHost = "smtp.example.com",
            SmtpPort = 0, // Sai: port = 0 ngoài 1..65535
            SecurityMode = SmtpSecurityMode.STARTTLS,
            AuthType = EmailAuthType.NONE,
            FromEmail = "noreply@bizconnect.vn",
            FromDisplayName = "BizConnect System",
            Status = CatalogStatus.INACTIVE,
            Version = 1,
            CreatedAt = now,
            UpdatedAt = now
        };

        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(config));
    }

    [Fact(DisplayName = "FN-059-02-TC01: Template đang ACTIVE thiếu ActivatedAt")]
    public void FN059_02_TC01_TemplateVersion_ActiveWithoutActivatedAt_ThrowsException()
    {
        var now = DateTimeOffset.UtcNow;
        var version = new NotificationTemplateVersion
        {
            TemplateVersionId = Guid.NewGuid(),
            NotificationTemplateId = Guid.NewGuid(),
            Channel = NotificationChannel.EMAIL,
            VersionNo = 1,
            SubjectTemplate = "Xác nhận",
            BodyTemplate = "<p>Nội dung</p>",
            IsActive = true,
            ActivatedAt = null, // Sai: ACTIVE nhưng ActivatedAt lại null
            CreatedAt = now
        };

        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(version));
    }

    // --- Bổ sung Report 5: ca Normal/Abnormal/Boundary còn thiếu ---

    [Fact(DisplayName = "FN-057-03-TC08: Đăng ký thiết bị Android hợp lệ")]
    public void FN057_03_TC08_PushDevice_ValidInstallationAndToken_Passes()
    {
        var now = DateTimeOffset.UtcNow;
        var request = new RegisterPushDeviceRequest("android-install_01:abcdefghij", null);
        var token = new DeviceToken
        {
            DeviceTokenId = Guid.NewGuid(),
            AccountId = Guid.NewGuid(),
            Platform = DevicePlatform.ANDROID,
            TokenHash = new byte[32],
            TokenCiphertext = new byte[29],
            CreatedAt = now,
            LastSeenAt = now
        };

        var ex = Record.Exception(() =>
        {
            MobilePushRules.Validate(Guid.NewGuid(), request);
            NotificationRules.Validate(token);
        });
        Assert.Null(ex);
    }

    [Fact(DisplayName = "FN-057-03-TC09: InstallationId dài 19/20/200/201 ký tự")]
    public void FN057_03_TC09_MobilePush_InstallationIdLengthBoundary()
    {
        var account = Guid.NewGuid();

        Assert.Throws<AdminFault>(() => MobilePushRules.Validate(account, new RegisterPushDeviceRequest(new string('a', 19))));
        MobilePushRules.Validate(account, new RegisterPushDeviceRequest(new string('a', 20)));
        MobilePushRules.Validate(account, new RegisterPushDeviceRequest(new string('a', 200)));
        Assert.Throws<AdminFault>(() => MobilePushRules.Validate(account, new RegisterPushDeviceRequest(new string('a', 201))));
    }

    [Fact(DisplayName = "FN-058-01-TC02: Cấu hình SMTP ACTIVE mặc định có credential")]
    public void FN058_01_TC02_EmailConfiguration_ActiveDefaultWithCredential_Passes()
    {
        var now = DateTimeOffset.UtcNow;
        var config = new EmailConfiguration
        {
            EmailConfigurationId = Guid.NewGuid(),
            SmtpHost = "smtp.example.com",
            SmtpPort = 587,
            SecurityMode = SmtpSecurityMode.STARTTLS,
            AuthType = EmailAuthType.APP_PASSWORD,
            Username = "noreply@bizconnect.vn",
            CredentialCiphertext = new byte[48],
            CredentialKeyVersion = "v1",
            FromEmail = "noreply@bizconnect.vn",
            FromDisplayName = "BizConnect System",
            Status = CatalogStatus.ACTIVE,
            IsDefault = true,
            CreatedByAccountId = Guid.NewGuid(),
            Version = 1,
            CreatedAt = now,
            UpdatedAt = now
        };

        var ex = Record.Exception(() => NotificationRules.Validate(config));
        Assert.Null(ex);
    }

    [Fact(DisplayName = "FN-058-01-TC03: SMTP port tại 1, 65535 và 65536")]
    public void FN058_01_TC03_EmailConfiguration_PortBoundary()
    {
        var now = DateTimeOffset.UtcNow;
        EmailConfiguration Config(int port) => new()
        {
            EmailConfigurationId = Guid.NewGuid(),
            SmtpHost = "smtp.example.com",
            SmtpPort = port,
            SecurityMode = SmtpSecurityMode.SSL_TLS,
            AuthType = EmailAuthType.NONE,
            FromEmail = "noreply@bizconnect.vn",
            FromDisplayName = "BizConnect System",
            Status = CatalogStatus.INACTIVE,
            CreatedByAccountId = Guid.NewGuid(),
            Version = 1,
            CreatedAt = now,
            UpdatedAt = now
        };

        NotificationRules.Validate(Config(1));
        NotificationRules.Validate(Config(65535));
        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(Config(65536)));
    }

    [Fact(DisplayName = "FN-059-02-TC02: Kích hoạt phiên bản có ActivatedAt hợp lệ")]
    public void FN059_02_TC02_TemplateVersion_ActiveWithActivatedAt_Passes()
    {
        var now = DateTimeOffset.UtcNow;
        var version = new NotificationTemplateVersion
        {
            TemplateVersionId = Guid.NewGuid(),
            NotificationTemplateId = Guid.NewGuid(),
            Channel = NotificationChannel.EMAIL,
            VersionNo = 2,
            SubjectTemplate = "Xác nhận",
            BodyTemplate = "<p>Nội dung</p>",
            IsActive = true,
            CreatedAt = now,
            ActivatedAt = now.AddMinutes(1)
        };

        var ex = Record.Exception(() => NotificationRules.Validate(version));
        Assert.Null(ex);
    }

    [Fact(DisplayName = "FN-059-02-TC03: ActivatedAt sớm hơn thời điểm tạo phiên bản")]
    public void FN059_02_TC03_TemplateVersion_ActivatedBeforeCreated_ThrowsException()
    {
        var now = DateTimeOffset.UtcNow;
        var version = new NotificationTemplateVersion
        {
            TemplateVersionId = Guid.NewGuid(),
            NotificationTemplateId = Guid.NewGuid(),
            Channel = NotificationChannel.EMAIL,
            VersionNo = 2,
            BodyTemplate = "<p>Nội dung</p>",
            IsActive = true,
            CreatedAt = now,
            ActivatedAt = now.AddMinutes(-1)
        };

        Assert.Throws<ArgumentException>(() => NotificationRules.Validate(version));
    }
}
