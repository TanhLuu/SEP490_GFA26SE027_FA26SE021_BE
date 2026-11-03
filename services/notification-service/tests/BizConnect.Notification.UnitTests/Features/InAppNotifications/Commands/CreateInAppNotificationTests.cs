using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.InAppNotifications;
using BizConnect.Notification.Application.Features.InAppNotifications.Commands.CreateInAppNotification;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.InAppNotifications.Commands;

// FN-055-04 Receive an in-app notification raised by another service
public sealed class CreateInAppNotificationTests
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

    [Fact, UnitCase("FN-055-04", "UTCID01", "N", Pre = "Membership service owns MEMBERSHIP_ACTIVATED", Input = "event for 2 recipients",
        Return = "Stored for both recipients and pushed in realtime to each")]
    public async Task FN055_04_UTCID01_StoresAndPublishesToEveryRecipient()
    {
        var (a, b) = (Guid.NewGuid(), Guid.NewGuid());

        var result = await Create(TestData.InApp(a, b));

        Assert.Equal((false, 2), (result.Duplicate, result.Recipients));
        Assert.Equal([a, b], _publisher.Published.Select(x => x.AccountId));
    }

    [Fact, UnitCase("FN-055-04", "UTCID02", "N", Pre = "The same producer event was already stored", Input = "same event id again",
        Return = "Duplicate = true; nothing stored or pushed again")]
    public async Task FN055_04_UTCID02_ReplayedEventCreatesNothingNew()
    {
        var request = TestData.InApp(Guid.NewGuid());
        await Create(request);

        Assert.True((await Create(request)).Duplicate);
        Assert.Single(_store.Rows);
        Assert.Single(_publisher.Published);
    }

    [Fact, UnitCase("FN-055-04", "UTCID03", "N", Pre = "Realtime hub is down", Input = "valid event", Return = "Notification still stored")]
    public async Task FN055_04_UTCID03_RealtimeFailureDoesNotUndoTheNotification()
    {
        _publisher.Failure = new InvalidOperationException("hub down");

        Assert.Equal(1, (await Create(TestData.InApp(Guid.NewGuid()))).Recipients);
        Assert.Single(_store.Rows);
    }

    [Fact, UnitCase("FN-055-04", "UTCID04", "A", Pre = "MEMBERSHIP_ACTIVATED belongs to company-membership-service",
        Input = "same topic sent by b2b-networking-service", Return = "Rejected, nothing stored", Exception = "AdminFault 400 IN_APP_NOTIFICATION_INVALID")]
    public Task FN055_04_UTCID04_TopicOfAnotherProducerIsRejected() => Invalid(TestData.InApp(Guid.NewGuid()), producer: "b2b-networking-service");

    [Fact, UnitCase("FN-055-04", "UTCID05", "B", Pre = "None", Input = "1001 recipients (limit 1000)", Return = "Rejected",
        Exception = "AdminFault 400 IN_APP_NOTIFICATION_INVALID")]
    public Task FN055_04_UTCID05_MoreThanThousandRecipientsIsRejected() =>
        Invalid(TestData.InApp(Enumerable.Range(0, 1001).Select(_ => Guid.NewGuid()).ToArray()));

    [Fact, UnitCase("FN-055-04", "UTCID06", "A", Pre = "None", Input = "the same recipient twice", Return = "Rejected",
        Exception = "AdminFault 400 IN_APP_NOTIFICATION_INVALID")]
    public Task FN055_04_UTCID06_DuplicateRecipientIsRejected()
    {
        var account = Guid.NewGuid();
        return Invalid(TestData.InApp(account, account));
    }
}
