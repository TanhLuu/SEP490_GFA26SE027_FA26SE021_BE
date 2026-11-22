using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.InAppNotifications.Commands.CreateInAppNotification;
using BizConnect.Notification.Application.Features.InAppNotifications;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.InAppNotifications.Commands.CreateInAppNotification;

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
    }

    [Fact]
    public async Task StoresAndPublishesToEveryRecipient()
    {
        var (a, b) = (Guid.NewGuid(), Guid.NewGuid());

        var result = await Create(TestData.InApp(a, b));

        Assert.Equal((false, 2), (result.Duplicate, result.Recipients));
        Assert.Equal([a, b], _publisher.Published.Select(x => x.AccountId));
    }

    [Fact]
    public async Task ReplayedEventCreatesNothingNew()
    {
        var request = TestData.InApp(Guid.NewGuid());
        await Create(request);

        Assert.True((await Create(request)).Duplicate);
        Assert.Single(_store.Rows);
        Assert.Single(_publisher.Published);
    }

    [Fact]
    public Task TopicOfAnotherProducerIsRejected() => Invalid(TestData.InApp(Guid.NewGuid()), producer: "b2b-networking-service");
}
