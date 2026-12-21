using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailTemplates;
using BizConnect.Notification.Application.Features.EmailTemplates.Commands.SetTemplateVersionActive;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.EmailTemplates.Commands.SetTemplateVersionActive;

/// <summary>Enforces single active template version per template and optimistic concurrency checks.</summary>
[Trait("Scope", "Core")]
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

    [Trait("Type", "N")]
    [Fact]
    public async Task ActivatesVersionAndReleasesPrevious()
    {
        // Arrange & Act
        var view = await Activate(_v2.TemplateVersionId, _v1.TemplateVersionId);

        // Assert: only the newly activated version remains active.
        Assert.Equal((true, (DateTimeOffset?)_clock.Now), (view.IsActive, view.ActivatedAt));
        Assert.False(_v1.IsActive);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task ActivatingTheActiveVersionChangesNothing()
    {
        // Arrange
        var activatedAt = _v1.ActivatedAt;

        // Act
        var view = await Activate(_v1.TemplateVersionId, _v1.TemplateVersionId);

        // Assert
        Assert.True(view.IsActive);
        Assert.Equal(activatedAt, _v1.ActivatedAt);
        Assert.False(_v2.IsActive);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task StaleExpectedActiveVersionIsRejected()
    {
        // Arrange & Act
        var error = await Assert.ThrowsAsync<AdminFault>(() => Activate(_v2.TemplateVersionId, Guid.NewGuid()));

        // Assert: stale expectedActive must not deactivate the current version or activate the target.
        Assert.Equal((409, "CONCURRENCY_CONFLICT"), (error.Status, error.Code));
        Assert.True(_v1.IsActive);
        Assert.False(_v2.IsActive);
    }
}
