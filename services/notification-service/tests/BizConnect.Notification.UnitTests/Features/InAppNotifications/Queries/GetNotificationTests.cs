using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.InAppNotifications;
using BizConnect.Notification.Application.Features.InAppNotifications.Queries.GetNotification;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.InAppNotifications.Queries;

// FN-055-01 View notification list and details
public sealed class GetNotificationTests
{
    private readonly FakeInAppNotificationStore _store = new();
    private readonly Guid _me = Guid.NewGuid();

    private Task<InAppNotificationView> Get(Guid id) => new GetNotificationQueryHandler(_store).Handle(new GetNotificationQuery(_me, id), default);

    [Fact, UnitCase("FN-055-01", "UTCID04", "N", Pre = "Account owns the notification", Input = "notification id", Return = "The notification detail")]
    public async Task FN055_01_UTCID04_ReturnsOwnNotification()
    {
        var mine = _store.Add(_me, TestData.T0);

        Assert.Equal(mine, await Get(mine.NotificationId));
    }

    [Fact, UnitCase("FN-055-01", "UTCID05", "A", Pre = "Notification belongs to another account", Input = "that notification id",
        Return = "Not disclosed", Exception = "AdminFault 404 NOTIFICATION_NOT_FOUND")]
    public async Task FN055_01_UTCID05_AnotherAccountsNotificationIsNotFound()
    {
        var theirs = _store.Add(Guid.NewGuid(), TestData.T0);

        var error = await Assert.ThrowsAsync<AdminFault>(() => Get(theirs.NotificationId));

        Assert.Equal((404, "NOTIFICATION_NOT_FOUND"), (error.Status, error.Code));
    }
}
