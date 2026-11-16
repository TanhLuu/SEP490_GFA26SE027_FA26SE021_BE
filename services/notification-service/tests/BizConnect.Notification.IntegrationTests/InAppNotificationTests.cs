using BizConnect.Notification.Application.Features.InAppNotifications;
using BizConnect.Notification.Application.Features.MobilePush;
using BizConnect.Notification.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.Notification.IntegrationTests;

// Feature 12 "Notifications" of the Test Report.
public sealed class InAppNotificationTests(NotificationDatabase fixture) : IClassFixture<NotificationDatabase>
{
    private sealed class PushOff : IFcmRuntimeConfigurationSource
    {
        public Task<FcmState> GetStateAsync(CancellationToken ct) => Task.FromResult(new FcmState(false, null));
        public Task<FcmRuntimeConfiguration> GetRuntimeAsync(CancellationToken ct) => throw new InvalidOperationException("FCM must not be contacted by this test");
    }
    [Fact(DisplayName = "IT-NOTIFY-001: A replayed event creates no second notification or recipient")]
    public async Task IT_NOTIFY_001_ReplayedEventIsIdempotent()
    {
        var account = Guid.NewGuid(); var request = new InAppNotificationRequest(Guid.NewGuid(), "SUPPORT_UPDATED", null, "Hỗ trợ", "Đã cập nhật", "SUPPORT_REQUEST", Guid.NewGuid(), [account]); var now = DateTimeOffset.UtcNow;
        await using var first = fixture.Open(); var store = new InAppNotificationStore(first, new PushOff()); var created = await store.CreateAsync("platform-tenant-service", request, now, default);
        await using var second = fixture.Open(); var replay = await new InAppNotificationStore(second, new PushOff()).CreateAsync("platform-tenant-service", request, now, default);
        Assert.Equal(created.Result.NotificationId, replay.Result.NotificationId); Assert.True(replay.Result.Duplicate); Assert.Empty(replay.Created);
        Assert.Equal(1, await second.Notifications.CountAsync(x => x.SourceEventId == request.EventId));
        Assert.Equal(1, await second.NotificationRecipients.CountAsync(x => x.NotificationId == created.Result.NotificationId));
    }
    [Fact(DisplayName = "IT-NOTIFY-002: Read and read-all affect only the recipient and not notifications that arrive later")]
    public async Task IT_NOTIFY_002_ReadStateIsPerRecipient()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var now = new DateTimeOffset(2026, 10, 29, 0, 0, 0, TimeSpan.Zero); await using var db = fixture.Open(); var store = new InAppNotificationStore(db, new PushOff());
        var created = await store.CreateAsync("platform-tenant-service", new(Guid.NewGuid(), "SUPPORT_UPDATED", null, "Hỗ trợ", "Tin cũ", "SUPPORT_REQUEST", Guid.NewGuid(), [a, b]), now, default);
        var id = created.Created.Single(x => x.AccountId == a).View.NotificationId;
        Assert.Null(await store.GetAsync(Guid.NewGuid(), id, default)); Assert.False(await store.MarkReadAsync(b, id, now, default));
        await store.CreateAsync("platform-tenant-service", new(Guid.NewGuid(), "SUPPORT_UPDATED", null, "Hỗ trợ", "Tin mới", "SUPPORT_REQUEST", Guid.NewGuid(), [a]), now.AddMinutes(1), default);
        Assert.Equal(1, await store.MarkAllReadAsync(a, now, default)); Assert.Equal(1, await store.UnreadCountAsync(a, default)); Assert.Equal(1, await store.UnreadCountAsync(b, default));
    }
}
