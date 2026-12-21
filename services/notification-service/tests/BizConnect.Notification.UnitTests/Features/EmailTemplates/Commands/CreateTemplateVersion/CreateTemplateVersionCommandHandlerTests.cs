using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailTemplates;
using BizConnect.Notification.Application.Features.EmailTemplates.Commands.CreateTemplateVersion;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailTemplates.Commands.CreateTemplateVersion;

/// <summary>Creates sequential inactive template versions and enforces required placeholders.</summary>
[Trait("Scope", "Core")]
public sealed class CreateTemplateVersionCommandHandlerTests
{
    private readonly FakeEmailTemplateStore _store = new();
    private readonly NotificationTemplate _template = TestData.Template();

    public CreateTemplateVersionCommandHandlerTests() => _store.Templates.Add(_template);

    private Task<TemplateVersionView> Create(string subject = TestData.ResetSubject, string body = TestData.ResetBody, Guid? templateId = null) =>
        new CreateTemplateVersionCommandHandler(_store, new TestClock(TestData.T0.AddDays(1))).Handle(
            new CreateTemplateVersionCommand(templateId ?? _template.NotificationTemplateId, new NewTemplateVersion(subject, body)), default);

    private async Task Rejected(int status, string code, string subject = TestData.ResetSubject, string body = TestData.ResetBody, Guid? templateId = null)
    {
        var error = await Assert.ThrowsAsync<AdminFault>(() => Create(subject, body, templateId));
        Assert.Equal((status, code), (error.Status, error.Code));
        Assert.Empty(_store.Versions);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task CreatesNextInactiveVersion()
    {
        // Arrange
        _store.Versions.AddRange([TestData.Version(_template, 1), TestData.Version(_template, 2, active: true)]);

        // Act
        var view = await Create();

        // Assert: new versions start inactive so drafts never auto-publish.
        Assert.Equal((3, false), (view.VersionNo, view.IsActive));
    }

    [Trait("Type", "A")]
    [Fact]
    public Task MissingRequiredPlaceholderIsRejected() =>
        // Arrange, Act & Assert: password reset template requires displayName, code, actionUrl, expiresAt.
        Rejected(400, "TEMPLATE_PLACEHOLDER_INVALID", body: "<p><a href=\"{{actionUrl}}\">Đặt lại</a></p>");
}
