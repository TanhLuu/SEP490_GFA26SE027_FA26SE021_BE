using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailTemplates;
using BizConnect.Notification.Application.Features.EmailTemplates.Commands.SetTemplateVersionActive;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailTemplates.Commands;

// FN-057-02 Activate an email version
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

    [Fact, UnitCase("FN-057-02", "UTCID03", "B", Pre = "Version 1 already active", Input = "activate v1 again, expected active v1", Return = "Nothing changes; v1 keeps its activation time")]
    public async Task FN057_02_UTCID03_ActivatingTheActiveVersionChangesNothing()
    {
        var activatedAt = _v1.ActivatedAt;

        var view = await Activate(_v1.TemplateVersionId, _v1.TemplateVersionId);

        Assert.True(view.IsActive);
        Assert.Equal(activatedAt, _v1.ActivatedAt);
        Assert.False(_v2.IsActive);
    }
}
