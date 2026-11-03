using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailTemplates;
using BizConnect.Notification.Application.Features.EmailTemplates.Commands.CreateTemplateVersion;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailTemplates.Commands;

// FN-057-01 View templates and create email version
public sealed class CreateTemplateVersionTests
{
    private readonly FakeEmailTemplateStore _store = new();
    private readonly NotificationTemplate _template = TestData.Template();

    public CreateTemplateVersionTests() => _store.Templates.Add(_template);

    private Task<TemplateVersionView> Create(string subject = TestData.ResetSubject, string body = TestData.ResetBody) =>
        new CreateTemplateVersionCommandHandler(_store, new TestClock(TestData.T0.AddDays(1))).Handle(
            new CreateTemplateVersionCommand(_template.NotificationTemplateId, new NewTemplateVersion(subject, body)), default);

    private async Task Rejected(string code, string subject = TestData.ResetSubject, string body = TestData.ResetBody)
    {
        var error = await Assert.ThrowsAsync<AdminFault>(() => Create(subject, body));
        Assert.Equal((400, code), (error.Status, error.Code));
        Assert.Empty(_store.Versions);
    }

    [Fact, UnitCase("FN-057-01", "UTCID03", "N", Pre = "Template has versions 1 and 2", Input = "valid subject and body",
        Return = "Version 3 created, not active yet")]
    public async Task FN057_01_UTCID03_CreatesNextInactiveVersion()
    {
        _store.Versions.AddRange([TestData.Version(_template, 1), TestData.Version(_template, 2, active: true)]);

        var view = await Create();

        Assert.Equal((3, false), (view.VersionNo, view.IsActive));
    }

    [Fact, UnitCase("FN-057-01", "UTCID04", "A", Pre = "None", Input = "body without the required {{expiresAt}}", Return = "Rejected",
        Exception = "AdminFault 400 TEMPLATE_PLACEHOLDER_INVALID")]
    public Task FN057_01_UTCID04_MissingRequiredPlaceholderIsRejected() =>
        Rejected("TEMPLATE_PLACEHOLDER_INVALID", body: "<p><a href=\"{{actionUrl}}\">Đặt lại</a></p>");

    [Fact, UnitCase("FN-057-01", "UTCID05", "A", Pre = "None", Input = "body containing <script>", Return = "Rejected",
        Exception = "AdminFault 400 EMAIL_TEMPLATE_INVALID")]
    public Task FN057_01_UTCID05_ScriptIsRejected() => Rejected("EMAIL_TEMPLATE_INVALID", body: TestData.ResetBody + "<script>alert(1)</script>");

    [Fact, UnitCase("FN-057-01", "UTCID06", "B", Pre = "None", Input = "subject of 301 characters (maximum 300)", Return = "Rejected",
        Exception = "AdminFault 400 EMAIL_TEMPLATE_INVALID")]
    public Task FN057_01_UTCID06_SubjectOverThreeHundredCharactersIsRejected() => Rejected("EMAIL_TEMPLATE_INVALID", subject: new string('S', 301));
}
