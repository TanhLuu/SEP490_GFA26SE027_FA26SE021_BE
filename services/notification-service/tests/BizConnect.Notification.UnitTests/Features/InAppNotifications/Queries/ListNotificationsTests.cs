using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.InAppNotifications;
using BizConnect.Notification.Application.Features.InAppNotifications.Queries.ListNotifications;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.InAppNotifications.Queries;

// FN-055-01 View notification list and details
public sealed class ListNotificationsTests
{
    private readonly FakeInAppNotificationStore _store = new();
    private readonly Guid _me = Guid.NewGuid();

    private Task<InAppNotificationPage> List(bool unreadOnly = false, int page = 1, int pageSize = 20) =>
        new ListNotificationsQueryHandler(_store).Handle(new ListNotificationsQuery(_me, unreadOnly, page, pageSize), default);

    [Fact, UnitCase("FN-055-01", "UTCID01", "N", Pre = "Account has 2 notifications (1 read), another account has 1",
        Input = "list page 1, size 20", Return = "Own 2 items newest first, Total 2, UnreadCount 1")]
    public async Task FN055_01_UTCID01_ListsOwnNotificationsNewestFirst()
    {
        var older = _store.Add(_me, TestData.T0, readAt: TestData.T0.AddMinutes(1));
        var newer = _store.Add(_me, TestData.T0.AddHours(1));
        _store.Add(Guid.NewGuid(), TestData.T0.AddHours(2));

        var page = await List();

        Assert.Equal([newer.NotificationId, older.NotificationId], page.Items.Select(x => x.NotificationId));
        Assert.Equal((2, 1), (page.Total, page.UnreadCount));
    }

    [Fact, UnitCase("FN-055-01", "UTCID02", "N", Pre = "Account has 1 read and 1 unread notification", Input = "unreadOnly = true",
        Return = "Only the unread notification")]
    public async Task FN055_01_UTCID02_UnreadOnlyHidesReadNotifications()
    {
        _store.Add(_me, TestData.T0, readAt: TestData.T0.AddMinutes(1));
        var unread = _store.Add(_me, TestData.T0.AddHours(1));

        Assert.Equal(unread.NotificationId, Assert.Single((await List(unreadOnly: true)).Items).NotificationId);
    }

    [Fact, UnitCase("FN-055-01", "UTCID03", "B", Pre = "None", Input = "page 0", Return = "Rejected", Exception = "AdminFault 400 INVALID_PAGINATION")]
    public async Task FN055_01_UTCID03_InvalidPageIsRejected()
    {
        var error = await Assert.ThrowsAsync<AdminFault>(() => List(page: 0));

        Assert.Equal((400, "INVALID_PAGINATION"), (error.Status, error.Code));
    }
}
