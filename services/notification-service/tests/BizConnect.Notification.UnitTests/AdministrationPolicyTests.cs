using System.Security.Cryptography;
using System.Text;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using Xunit;

namespace BizConnect.Notification.UnitTests;

public sealed class AdministrationPolicyTests
{
    [Fact]
    public void Configuration_validation_rejects_injection_authentication_gaps_and_mask_passwords()
    {
        var e = new EmailConfiguration { EmailConfigurationId = Guid.NewGuid(), NotificationProviderId = Guid.NewGuid(),
            CreatedByAccountId = Guid.NewGuid(), CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow,
            SmtpHost = "mail.example.test", SmtpPort = 1, FromEmail = "mailer@example.test", FromDisplayName = "BizConnect" };
        AdminValidation.Configuration(e); e.SmtpPort = 65535; AdminValidation.Configuration(e);
        foreach (var host in new[] { "mail.example.test", "localhost", "192.168.1.10", "2001:db8::1" })
        { e.SmtpHost = host; AdminValidation.Configuration(e); }
        foreach (var host in new[] { "mail..example.test", "mail.-example.test", "mail.example-.test", new string('a', 64) + ".test",
            "https://mail.example.test", "mail.example.test/path", "mail example.test", "mail\r\n.example.test", "999.1.1.1", "127.1", "2130706433" })
        { e.SmtpHost = host; Assert.Throws<AdminFault>(() => AdminValidation.Configuration(e)); }
        e.SmtpHost = "mail.example.test";
        foreach (var port in new[] { 0, 65536 }) { e.SmtpPort = port; Assert.Throws<AdminFault>(() => AdminValidation.Configuration(e)); }
        e.SmtpPort = 25; e.FromDisplayName = "Sender\r\nBcc: injected@example.test";
        Assert.Throws<AdminFault>(() => AdminValidation.Configuration(e)); e.FromDisplayName = "BizConnect";
        e.FromEmail = "invalid"; Assert.Throws<AdminFault>(() => AdminValidation.Configuration(e)); e.FromEmail = "mailer@example.test";
        e.AuthType = EmailAuthType.USER_PASSWORD; Assert.Equal("EMAIL_CREDENTIAL_REQUIRED", Assert.Throws<AdminFault>(() => AdminValidation.Configuration(e)).Code);
        e.Username = "mailer@example.test";
        foreach (var mode in new[] { EmailAuthType.USER_PASSWORD, EmailAuthType.APP_PASSWORD })
        { e.AuthType = mode; Assert.Equal("EMAIL_CREDENTIAL_REQUIRED", Assert.Throws<AdminFault>(() => AdminValidation.Configuration(e)).Code); }
        e.AuthType = EmailAuthType.USER_PASSWORD; e.CredentialCiphertext = new byte[30]; e.CredentialKeyVersion = "unit"; AdminValidation.Configuration(e);
        e.AuthType = EmailAuthType.OAUTH2; Assert.Throws<AdminFault>(() => AdminValidation.Configuration(e)); e.AuthType = EmailAuthType.USER_PASSWORD;
        foreach (var mask in new[] { " ", "********", "••••••••", new string('a', 4097) }) Assert.Throws<AdminFault>(() => AdminValidation.Replacement(mask));
        AdminValidation.Replacement(null); AdminValidation.Replacement(""); AdminValidation.Replacement("  preserved spaces  ");
        Assert.Throws<AdminFault>(() => AdminValidation.RawConfiguration(new(e.NotificationProviderId, null, "mail.example.test\r\n", 25,
            SmtpSecurityMode.NONE, EmailAuthType.NONE, null, null, e.FromEmail, e.FromDisplayName, null)));
        foreach (var newline in new[] { "\r", "\n", "\r\n" })
        {
            var request = new SaveEmailConfiguration(e.NotificationProviderId, null, " mail.example.test ", 2525,
                SmtpSecurityMode.STARTTLS, EmailAuthType.USER_PASSWORD, e.Username, null, e.FromEmail, e.FromDisplayName, "reply@example.test");
            AdminValidation.RawConfiguration(request);
            foreach (var invalid in new[] { request with { FromEmail = e.FromEmail + newline },
                request with { FromDisplayName = e.FromDisplayName + newline }, request with { ReplyToEmail = "reply@example.test" + newline } })
                Assert.Throws<AdminFault>(() => AdminValidation.RawConfiguration(invalid));
        }
    }
    [Fact]
    public void Template_policy_accepts_actual_seed_variables_and_rejects_unknown_malformed_missing_or_injected_content()
    {
        const string body = "Hello {{displayName}}, {{actionUrl}} expires {{expiresAt}}.";
        foreach (var code in new[] { "EMAIL_VERIFICATION_EMAIL", "PASSWORD_RESET_EMAIL" })
            TemplatePolicy.Validate(code, new("vi-VN", "Security email", body));
        TemplatePolicy.Validate("ASSOCIATION_STAFF_INVITATION_EMAIL", new("en-US", "Invitation", body + " {{associationName}} {{roleName}}"));
        foreach (var invalid in new[] { body + " {{eval}}", body + " {{object.Method()}}", body + " {{actionUrl}", "Missing required placeholders" })
            Assert.Throws<AdminFault>(() => TemplatePolicy.Validate("EMAIL_VERIFICATION_EMAIL", new("vi-VN", "Subject", invalid)));
        Assert.Throws<AdminFault>(() => TemplatePolicy.Validate("PASSWORD_RESET_EMAIL", new("bad_locale", "Subject", body)));
        Assert.Throws<AdminFault>(() => TemplatePolicy.Validate("PASSWORD_RESET_EMAIL", new("vi-VN", "Subject\r\nBcc: other", body)));
        Assert.Throws<AdminFault>(() => TemplatePolicy.Validate("PASSWORD_RESET_EMAIL", new("vi-VN", "Subject", new string('x', 100001))));
    }
    [Fact]
    public void Authenticated_encryption_round_trips_and_rejects_tamper_wrong_key_row_or_version()
    {
        var keys = new TestKeys(); var cipher = new CredentialCipher(keys); var id = Guid.NewGuid();
        var plaintext = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)) + "  ";
        var encrypted = cipher.Protect(plaintext, id);
        Assert.NotEqual(Encoding.UTF8.GetBytes(plaintext), encrypted.Ciphertext);
        Assert.Equal(plaintext, cipher.Unprotect(encrypted.Ciphertext, encrypted.KeyVersion, id));
        Assert.NotEqual(encrypted.Ciphertext, cipher.Protect(plaintext, id).Ciphertext);
        Assert.ThrowsAny<CryptographicException>(() => cipher.Unprotect(encrypted.Ciphertext, encrypted.KeyVersion, Guid.NewGuid()));
        Assert.ThrowsAny<CryptographicException>(() => cipher.Unprotect(encrypted.Ciphertext, "other", id));
        Assert.ThrowsAny<CryptographicException>(() => new CredentialCipher(new TestKeys()).Unprotect(encrypted.Ciphertext, encrypted.KeyVersion, id));
        encrypted.Ciphertext[^1] ^= 1;
        Assert.ThrowsAny<CryptographicException>(() => cipher.Unprotect(encrypted.Ciphertext, encrypted.KeyVersion, id));
        Assert.ThrowsAny<CryptographicException>(() => cipher.Unprotect(new byte[29], encrypted.KeyVersion, id));
    }
    private sealed class TestKeys : ICredentialKeySource
    {
        private readonly byte[] key = RandomNumberGenerator.GetBytes(32);
        public string CurrentVersion => "unit";
        public byte[] GetKey(string version) => key.ToArray();
    }
}
