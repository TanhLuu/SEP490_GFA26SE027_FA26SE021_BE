using BizConnect.Notification.Application.Features.MobilePush;
using BizConnect.Notification.Application.Features.MobilePush.Commands.DispatchMobilePush;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.MobilePush.Commands;

// FN-055-05 Deliver an in-app notification to the account's Android phone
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
            new PushNotificationState(_account, true, false, "B2B_MESSAGE", "Tin nhắn mới", "Công ty A vừa nhắn cho bạn."));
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

    [Fact, UnitCase("FN-055-05", "UTCID01", "N", Pre = "Due job, active Android device of the recipient, unread notification",
        Input = "dispatch", Return = "Sent with the notification text on the messages channel; job completed")]
    public async Task FN055_05_UTCID01_SendsEligibleNotification()
    {
        var lease = Job();

        Assert.True(await Dispatch());

        Assert.Equal(new PushContent("Tin nhắn mới", "Công ty A vừa nhắn cho bạn.", PushChannels.Messages), Assert.Single(_transport.Sent).Content);
        Assert.Equal((true, (string?)null, true), (lease.Completed, lease.CompletedWith, lease.Saved));
    }

    [Fact, UnitCase("FN-055-05", "UTCID02", "N", Pre = "Push turned off on the server", Input = "dispatch", Return = "false; no job claimed")]
    public async Task FN055_05_UTCID02_DisabledPushClaimsNothing()
    {
        _fcm.Enabled = false;
        Job();

        Assert.False(await Dispatch());
        Assert.Equal(0, _queue.Claims);
    }

    [Fact, UnitCase("FN-055-05", "UTCID03", "B", Pre = "Job created 60 minutes ago, lifetime 60 minutes", Input = "dispatch",
        Return = "Completed as PUSH_EXPIRED, nothing sent")]
    public Task FN055_05_UTCID03_ExpiredJobIsSkipped()
    {
        var lease = Job();
        lease.OccurredAt = Now.AddMinutes(-60);
        return Skipped(lease, "PUSH_EXPIRED");
    }

    [Fact, UnitCase("FN-055-05", "UTCID04", "N", Pre = "Recipient turned push off for this topic", Input = "dispatch",
        Return = "Completed as PUSH_NO_LONGER_APPLICABLE, nothing sent")]
    public Task FN055_05_UTCID04_OptedOutRecipientIsSkipped() =>
        Skipped(Job(t => t with { Notification = t.Notification! with { OptedOut = true } }), "PUSH_NO_LONGER_APPLICABLE");

    [Fact, UnitCase("FN-055-05", "UTCID05", "B", Pre = "Device last seen exactly 90 days ago (oldest still served)", Input = "dispatch", Return = "Sent")]
    public async Task FN055_05_UTCID05_DeviceSeenNinetyDaysAgoStillReceives()
    {
        Job(t => t with { Device = t.Device! with { LastSeenAt = Now.AddDays(-90) } });

        await Dispatch();

        Assert.Single(_transport.Sent);
    }

    [Fact, UnitCase("FN-055-05", "UTCID06", "A", Pre = "The shared phone is now signed in to another account", Input = "dispatch",
        Return = "Completed as PUSH_NO_LONGER_APPLICABLE; the other account never sees it")]
    public Task FN055_05_UTCID06_DeviceOfAnotherAccountIsSkipped() =>
        Skipped(Job(t => t with { Device = t.Device! with { AccountId = Guid.NewGuid() } }), "PUSH_NO_LONGER_APPLICABLE");

    [Fact, UnitCase("FN-055-05", "UTCID07", "N", Pre = "Firebase reports the token as unregistered", Input = "dispatch",
        Return = "Device marked invalid; job completed")]
    public async Task FN055_05_UTCID07_InvalidTokenRetiresDevice()
    {
        var lease = Job();
        _transport.Result = new(PushSendStatus.InvalidToken, "UNREGISTERED");

        await Dispatch();

        Assert.Equal((true, true), (lease.DeviceInvalidated, lease.Completed));
    }

    [Fact, UnitCase("FN-055-05", "UTCID08", "A", Pre = "Firebase rejects the message permanently", Input = "dispatch",
        Return = "Job failed for good with the Firebase code (no retry)")]
    public async Task FN055_05_UTCID08_RejectedMessageFailsWithoutRetry()
    {
        var lease = Job();
        _transport.Result = new(PushSendStatus.Rejected, "INVALID_ARGUMENT");

        await Dispatch();

        Assert.Equal(("INVALID_ARGUMENT", true), lease.FailedWith);
    }

    [Fact, UnitCase("FN-055-05", "UTCID09", "A", Pre = "Firebase temporarily unavailable", Input = "dispatch",
        Return = "Job failed with FCM_UNAVAILABLE and will be retried")]
    public async Task FN055_05_UTCID09_TemporaryFailureIsRetried()
    {
        var lease = Job();
        _transport.Result = new(PushSendStatus.Retry);

        await Dispatch();

        Assert.Equal(("FCM_UNAVAILABLE", false), lease.FailedWith);
    }

    [Fact, UnitCase("FN-055-05", "UTCID10", "A", Pre = "Job payload is not valid JSON", Input = "dispatch",
        Return = "Job failed for good with PUSH_JOB_INVALID")]
    public async Task FN055_05_UTCID10_MalformedJobFailsForGood()
    {
        var lease = Job();
        lease.MalformedPayload = true;

        await Dispatch();

        Assert.Equal(("PUSH_JOB_INVALID", true), lease.FailedWith);
    }
}
