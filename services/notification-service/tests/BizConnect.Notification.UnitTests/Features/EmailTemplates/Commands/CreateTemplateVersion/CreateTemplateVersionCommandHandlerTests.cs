using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailTemplates.Commands.CreateTemplateVersion;
using BizConnect.Notification.Application.Features.EmailTemplates;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailTemplates.Commands.CreateTemplateVersion;

public sealed class CreateTemplateVersionCommandHandlerTests
{
    private readonly FakeEmailTemplateStore _store = new();
    private readonly NotificationTemplate _template = TestData.Template();

    public CreateTemplateVersionCommandHandlerTests() => _store.Templates.Add(_template);

    private Task<TemplateVersionView> Create(string subject = TestData.ResetSubject, string body = TestData.ResetBody) =>
        new CreateTemplateVersionCommandHandler(_store, new TestClock(TestData.T0.AddDays(1))).Handle(
            new CreateTemplateVersionCommand(_template.NotificationTemplateId, new NewTemplateVersion(subject, body)), default);

    private async Task Rejected(string code, string subject = TestData.ResetSubject, string body = TestData.ResetBody)
    {
        var error = await Assert.ThrowsAsync<AdminFault>(() => Create(subject, body));
        Assert.Equal((400, code), (error.Status, error.Code));
        Assert.Empty(_store.Versions);
    }

    [Fact]
    public async Task CreatesNextInactiveVersion()
    {
        _store.Versions.AddRange([TestData.Version(_template, 1), TestData.Version(_template, 2, active: true)]);

        var view = await Create();

        Assert.Equal((3, false), (view.VersionNo, view.IsActive));
    }

    [Fact]
    public Task MissingRequiredPlaceholderIsRejected() =>
        Rejected("TEMPLATE_PLACEHOLDER_INVALID", body: "<p><a href=\"{{actionUrl}}\">Đặt lại</a></p>");
}
