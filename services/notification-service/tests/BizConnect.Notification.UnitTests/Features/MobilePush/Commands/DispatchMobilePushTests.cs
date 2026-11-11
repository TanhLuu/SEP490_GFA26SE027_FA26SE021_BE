using BizConnect.Notification.Application.Features.MobilePush;
using BizConnect.Notification.Application.Features.MobilePush.Commands.DispatchMobilePush;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.MobilePush.Commands;

// FN-055-03 Enable/disable push and register/revoke Android devices
public sealed class DispatchMobilePushTests
{
    private static readonly DateTimeOffset Now = TestData.T0.AddMinutes(5);
    private readonly FakeFcmConfiguration _fcm = new();
    private readonly FakePushQueue _queue = new();
    private readonly FakePushTransport _transport = new();
    private readonly FcmOptions _options = new() { Enabled = true, ProjectId = "bizconnect-prod", MessageLifetimeMinutes = 60 };
    private readonly Guid _account = Guid.NewGuid();

    /// <summary>A due job for an active Android device of the recipient, an unread notification and no opt-out.</summary>
    private FakePushLease Job(Func<MobilePushTarget, MobilePushTarget>? change = null)
    {
        var target = new MobilePushTarget("bizconnect-prod", Guid.NewGuid(), new PushDeviceState(_account, true, Now.AddDays(-1)),
            new PushNotificationState(_account, true, "B2B_MESSAGE", "Tin nhắn mới", "Công ty A vừa nhắn cho bạn."));
        var lease = new FakePushLease { OccurredAt = TestData.T0, Target = change is null ? target : change(target) };
        _queue.Next = lease;
        return lease;
    }

    private Task<bool> Dispatch() => new DispatchMobilePushCommandHandler(_queue, _transport, _options, _fcm, new TestClock(Now))
        .Handle(new DispatchMobilePushCommand(), default);

    private async Task Skipped(FakePushLease lease, string reason)
    {
        Assert.True(await Dispatch());
        Assert.Equal((true, reason, true), (lease.Completed, lease.CompletedWith, lease.Saved));
        Assert.Empty(_transport.Sent);
    }

    [Fact, UnitCase("FN-055-03", "UTCID03", "N", Pre = "Due job, active Android device of the recipient, unread notification",
        Input = "dispatch", Return = "Sent with the notification text on the messages channel; job completed")]
    public async Task FN055_03_UTCID03_SendsEligibleNotification()
    {
        var lease = Job();

        Assert.True(await Dispatch());

        Assert.Equal(new PushContent("Tin nhắn mới", "Công ty A vừa nhắn cho bạn.", PushChannels.Messages), Assert.Single(_transport.Sent).Content);
        Assert.Equal((true, (string?)null, true), (lease.Completed, lease.CompletedWith, lease.Saved));
    }

    [Fact, UnitCase("FN-055-03", "UTCID05", "A", Pre = "The shared phone is now signed in to another account", Input = "dispatch",
        Return = "Completed as PUSH_NO_LONGER_APPLICABLE; the other account never sees it")]
    public Task FN055_03_UTCID05_DeviceOfAnotherAccountIsSkipped() =>
        Skipped(Job(t => t with { Device = t.Device! with { AccountId = Guid.NewGuid() } }), "PUSH_NO_LONGER_APPLICABLE");

}
