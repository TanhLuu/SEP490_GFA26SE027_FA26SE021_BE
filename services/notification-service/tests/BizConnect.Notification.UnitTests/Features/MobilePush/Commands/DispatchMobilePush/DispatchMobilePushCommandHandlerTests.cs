using BizConnect.Notification.Application.Features.MobilePush;
using BizConnect.Notification.Application.Features.MobilePush.Commands.DispatchMobilePush;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.MobilePush.Commands.DispatchMobilePush;

/// <summary>Dispatches mobile push only to eligible active devices of the intended recipient and skips revoked or cross-account targets.</summary>
[Trait("Scope", "Core")]
public sealed class DispatchMobilePushCommandHandlerTests
{
    private static readonly DateTimeOffset Now = TestData.T0.AddMinutes(5);
    private readonly FakeFcmConfiguration _fcm = new();
    private readonly FakePushQueue _queue = new();
    private readonly FakePushTransport _transport = new();
    private readonly FcmOptions _options = new() { Enabled = true, ProjectId = "bizconnect-prod", MessageLifetimeMinutes = 60 };
    private readonly Guid _account = Guid.NewGuid();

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

    [Trait("Type", "N")]
    [Fact]
    public async Task SendsEligibleNotification()
    {
        // Arrange
        var lease = Job();

        // Act
        var dispatched = await Dispatch();

        // Assert
        Assert.True(dispatched);
        Assert.Equal(new PushContent("Tin nhắn mới", "Công ty A vừa nhắn cho bạn.", PushChannels.Messages), Assert.Single(_transport.Sent).Content);
        Assert.Equal((true, (string?)null, true), (lease.Completed, lease.CompletedWith, lease.Saved));
    }

    [Trait("Type", "A")]
    [Fact]
    public Task DeviceOfAnotherAccountIsSkipped() =>
        // Arrange, Act & Assert: cross-account device mismatch skips delivery without calling FCM.
        Skipped(Job(t => t with { Device = t.Device! with { AccountId = Guid.NewGuid() } }), "PUSH_NO_LONGER_APPLICABLE");

    [Trait("Type", "A")]
    [Fact]
    public async Task InvalidTokenDisablesDeviceWithoutRetry()
    {
        var lease = Job();
        _transport.Result = new(PushSendStatus.InvalidToken);

        await Dispatch();

        Assert.True(lease.DeviceInvalidated);
        Assert.True(lease.Completed);
        Assert.True(lease.Saved);
        Assert.Null(lease.FailedWith);
    }

    [Trait("Type", "A")]
    [Theory]
    [InlineData(true, "PUSH_TOKEN_KEY_UNAVAILABLE")]
    [InlineData(false, "FCM_UNAVAILABLE")]
    public async Task TemporaryFailureKeepsDeviceAndAllowsRetry(bool keyUnavailable, string code)
    {
        var lease = Job();
        lease.KeyUnavailable = keyUnavailable;
        _transport.Result = new(PushSendStatus.Retry);

        await Dispatch();

        Assert.Equal((code, false), lease.FailedWith);
        Assert.True(lease.Saved);
        Assert.False(lease.DeviceInvalidated);
        Assert.False(lease.Completed);
        Assert.Equal(keyUnavailable ? 0 : 1, _transport.Sent.Count);
    }

    [Trait("Type", "B")]
    [Fact]
    public Task ExpiredMessageIsNeverSent()
    {
        var lease = Job();
        lease.OccurredAt = Now.AddMinutes(-60);
        return Skipped(lease, "PUSH_EXPIRED");
    }
}
