using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailTemplates;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailTemplates;

// The email verification template carries the 6-digit code, not a link.
public sealed class VerificationCodeTemplateTests
{
    private const string Body = "<p>Xin chào {{displayName}},</p><p>Mã xác minh: <strong>{{code}}</strong></p><p>Hết hạn lúc {{expiresAt}}.</p>";

    [Fact]
    public void Code_template_is_accepted() =>
        TemplatePolicy.Validate("EMAIL_VERIFICATION_EMAIL", new NewTemplateVersion("Mã xác minh BizConnect: {{code}}", Body));

    [Fact]
    public void Link_template_is_no_longer_accepted_for_verification()
    {
        var fault = Assert.Throws<AdminFault>(() => TemplatePolicy.Validate("EMAIL_VERIFICATION_EMAIL",
            new NewTemplateVersion("Xác minh email", "<p><a href=\"{{actionUrl}}\">Xác minh</a> trước {{expiresAt}}</p>")));
        Assert.Equal(400, fault.Status);
    }
}
