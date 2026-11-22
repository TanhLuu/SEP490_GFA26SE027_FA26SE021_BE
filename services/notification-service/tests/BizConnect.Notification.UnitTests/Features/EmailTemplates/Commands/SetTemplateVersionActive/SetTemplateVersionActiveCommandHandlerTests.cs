using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailTemplates.Commands.SetTemplateVersionActive;
using BizConnect.Notification.Application.Features.EmailTemplates;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailTemplates.Commands.SetTemplateVersionActive;

public sealed class SetTemplateVersionActiveCommandHandlerTests
{
    private readonly FakeEmailTemplateStore _store = new();
    private readonly TestClock _clock = new(TestData.T0.AddDays(1));
    private readonly NotificationTemplate _template = TestData.Template();
    private readonly NotificationTemplateVersion _v1;
    private readonly NotificationTemplateVersion _v2;

    public SetTemplateVersionActiveCommandHandlerTests()
    {
        _store.Templates.Add(_template);
        _v1 = TestData.Version(_template, 1, active: true);
        _v2 = TestData.Version(_template, 2);
        _store.Versions.AddRange([_v1, _v2]);
    }

    private Task<TemplateVersionView> Activate(Guid version, Guid? expectedActive) =>
        new SetTemplateVersionActiveCommandHandler(_store, _clock).Handle(
            new SetTemplateVersionActiveCommand(_template.NotificationTemplateId, version, new ActivateTemplateVersion(expectedActive)), default);

    [Fact]
    public async Task ActivatesVersionAndReleasesPrevious()
    {
        var view = await Activate(_v2.TemplateVersionId, _v1.TemplateVersionId);

        Assert.Equal((true, (DateTimeOffset?)_clock.Now), (view.IsActive, view.ActivatedAt));
        Assert.False(_v1.IsActive);
    }

    [Fact]
    public async Task ActivatingTheActiveVersionChangesNothing()
    {
        var activatedAt = _v1.ActivatedAt;

        var view = await Activate(_v1.TemplateVersionId, _v1.TemplateVersionId);

        Assert.True(view.IsActive);
        Assert.Equal(activatedAt, _v1.ActivatedAt);
        Assert.False(_v2.IsActive);
    }
}
