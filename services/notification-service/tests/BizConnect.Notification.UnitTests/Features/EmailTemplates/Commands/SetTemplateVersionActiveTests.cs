using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailTemplates;
using BizConnect.Notification.Application.Features.EmailTemplates.Commands.SetTemplateVersionActive;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailTemplates.Commands;

// FN-057-02 Activate email version
public sealed class SetTemplateVersionActiveTests
{
    private readonly FakeEmailTemplateStore _store = new();
    private readonly TestClock _clock = new(TestData.T0.AddDays(1));
    private readonly NotificationTemplate _template = TestData.Template();
    private readonly NotificationTemplateVersion _v1;
    private readonly NotificationTemplateVersion _v2;

    public SetTemplateVersionActiveTests()
    {
        _store.Templates.Add(_template);
        _v1 = TestData.Version(_template, 1, active: true);
        _v2 = TestData.Version(_template, 2);
        _store.Versions.AddRange([_v1, _v2]);
    }

    private Task<TemplateVersionView> Activate(Guid version, Guid? expectedActive) =>
        new SetTemplateVersionActiveCommandHandler(_store, _clock).Handle(
            new SetTemplateVersionActiveCommand(_template.NotificationTemplateId, version, new ActivateTemplateVersion(expectedActive)), default);

    private async Task Rejected(int status, string code)
    {
        var error = await Assert.ThrowsAsync<AdminFault>(() => Activate(_v2.TemplateVersionId, _v1.TemplateVersionId));
        Assert.Equal((status, code), (error.Status, error.Code));
        Assert.True(_v1.IsActive);
        Assert.False(_v2.IsActive);
    }

    [Fact, UnitCase("FN-057-02", "UTCID01", "N", Pre = "Version 1 active, version 2 inactive", Input = "activate v2, expected active v1",
        Return = "v2 active from now; v1 released")]
    public async Task FN057_02_UTCID01_ActivatesVersionAndReleasesPrevious()
    {
        var view = await Activate(_v2.TemplateVersionId, _v1.TemplateVersionId);

        Assert.Equal((true, (DateTimeOffset?)_clock.Now), (view.IsActive, view.ActivatedAt));
        Assert.False(_v1.IsActive);
    }

    [Fact, UnitCase("FN-057-02", "UTCID02", "A", Pre = "v1 active, but the admin's screen still shows v2 as active",
        Input = "activate v2, expected active v2", Return = "Rejected, nothing changed", Exception = "AdminFault 409 CONCURRENCY_CONFLICT")]
    public async Task FN057_02_UTCID02_StaleExpectedActiveVersionIsAConflict()
    {
        var error = await Assert.ThrowsAsync<AdminFault>(() => Activate(_v2.TemplateVersionId, _v2.TemplateVersionId));

        Assert.Equal((409, "CONCURRENCY_CONFLICT"), (error.Status, error.Code));
        Assert.True(_v1.IsActive);
    }

    [Fact, UnitCase("FN-057-02", "UTCID03", "A", Pre = "Template is inactive", Input = "activate v2", Return = "Rejected",
        Exception = "AdminFault 400 EMAIL_TEMPLATE_INVALID")]
    public Task FN057_02_UTCID03_InactiveTemplateIsRejected()
    {
        _template.Status = CatalogStatus.INACTIVE;
        return Rejected(400, "EMAIL_TEMPLATE_INVALID");
    }

    [Fact, UnitCase("FN-057-02", "UTCID04", "A", Pre = "v2 was saved before the current placeholder rules and lacks {{expiresAt}}",
        Input = "activate v2", Return = "Rejected", Exception = "AdminFault 400 TEMPLATE_PLACEHOLDER_INVALID")]
    public Task FN057_02_UTCID04_VersionBreakingCurrentRulesCannotBeActivated()
    {
        _v2.BodyTemplate = "<p><a href=\"{{actionUrl}}\">Đặt lại</a></p>";
        return Rejected(400, "TEMPLATE_PLACEHOLDER_INVALID");
    }

    [Fact, UnitCase("FN-057-02", "UTCID05", "A", Pre = "No template with this id", Input = "activate a version of it", Return = "Rejected", Exception = "AdminFault 404 EMAIL_TEMPLATE_NOT_FOUND")]
    public async Task FN057_02_UTCID05_UnknownTemplate()
    {
        var error = await Assert.ThrowsAsync<AdminFault>(() => new SetTemplateVersionActiveCommandHandler(_store, _clock).Handle(
            new SetTemplateVersionActiveCommand(Guid.NewGuid(), _v2.TemplateVersionId, new ActivateTemplateVersion(_v1.TemplateVersionId)), default));

        Assert.Equal((404, "EMAIL_TEMPLATE_NOT_FOUND"), (error.Status, error.Code));
    }

    [Fact, UnitCase("FN-057-02", "UTCID06", "A", Pre = "Template exists", Input = "activate an unknown version", Return = "Rejected; v1 stays active",
        Exception = "AdminFault 404 EMAIL_TEMPLATE_VERSION_NOT_FOUND")]
    public async Task FN057_02_UTCID06_UnknownVersion()
    {
        var error = await Assert.ThrowsAsync<AdminFault>(() => Activate(Guid.NewGuid(), _v1.TemplateVersionId));

        Assert.Equal((404, "EMAIL_TEMPLATE_VERSION_NOT_FOUND"), (error.Status, error.Code));
        Assert.True(_v1.IsActive);
    }

    [Fact, UnitCase("FN-057-02", "UTCID07", "B", Pre = "Version 1 already active", Input = "activate v1 again, expected active v1", Return = "Nothing changes; v1 keeps its activation time")]
    public async Task FN057_02_UTCID07_ActivatingTheActiveVersionChangesNothing()
    {
        var activatedAt = _v1.ActivatedAt;

        var view = await Activate(_v1.TemplateVersionId, _v1.TemplateVersionId);

        Assert.True(view.IsActive);
        Assert.Equal(activatedAt, _v1.ActivatedAt);
        Assert.False(_v2.IsActive);
    }
}
