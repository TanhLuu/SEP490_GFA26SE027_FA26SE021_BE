using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.InAppNotifications;
using BizConnect.Notification.Application.Features.InAppNotifications.Commands.CreateInAppNotification;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.InAppNotifications.Commands.CreateInAppNotification;

/// <summary>Validates in-app notification requests before storing and tolerates realtime publisher failures after persistence.</summary>
[Trait("Scope", "Core")]
public sealed class CreateInAppNotificationCommandHandlerTests
{
    private readonly FakeInAppNotificationStore _store = new();
    private readonly FakeInAppPublisher _publisher = new();

    private Task<InAppNotificationResult> Create(InAppNotificationRequest request, string producer = TestData.Producer) =>
        new CreateInAppNotificationCommandHandler(_store, _publisher, new TestClock(TestData.T0)).Handle(new CreateInAppNotificationCommand(producer, request), default);

    private async Task Invalid(InAppNotificationRequest request, string producer = TestData.Producer)
    {
        var error = await Assert.ThrowsAsync<AdminFault>(() => Create(request, producer));
        Assert.Equal((400, "IN_APP_NOTIFICATION_INVALID"), (error.Status, error.Code));
        Assert.Equal(0, _store.CreateCalls);
        Assert.Equal(0, _publisher.PublishCalls);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task StoresAndPublishesToEveryRecipient()
    {
        // Arrange
        var (a, b) = (Guid.NewGuid(), Guid.NewGuid());

        // Act
        var result = await Create(TestData.InApp(a, b));

        // Assert
        Assert.Equal((false, 2), (result.Duplicate, result.Recipients));
        Assert.Equal([a, b], _publisher.Published.Select(x => x.AccountId));
    }

    [Trait("Type", "A")]
    [Theory]
    [InlineData(" ")]
    [InlineData("community-event-service")]
    public Task ProducerMustOwnTheMembershipTopic(string producer) =>
        Invalid(TestData.InApp(Guid.NewGuid()), producer);

    [Trait("Type", "N")]
    [Fact]
    public async Task DuplicateEventDoesNotRepublish()
    {
        // Arrange
        var request = TestData.InApp(Guid.NewGuid());
        await Create(request);

        // Act
        var duplicate = await Create(request);

        // Assert: duplicate producer event does not emit a second realtime push.
        Assert.True(duplicate.Duplicate);
        Assert.Equal(1, _publisher.PublishCalls);
        Assert.Single(_publisher.Published);
    }
}
