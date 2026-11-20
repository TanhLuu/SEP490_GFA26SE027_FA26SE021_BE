using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.InAppNotifications;
using BizConnect.Notification.Application.Features.InAppNotifications.Queries.ListNotifications;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.InAppNotifications.Queries.ListNotifications;

public sealed class ListNotificationsQueryHandlerTests
{
    private readonly FakeInAppNotificationStore _store = new();
    private readonly Guid _me = Guid.NewGuid();

    private Task<InAppNotificationPage> List(bool unreadOnly = false, int page = 1, int size = 20) =>
        new ListNotificationsQueryHandler(_store).Handle(new(_me, unreadOnly, page, size), default);

    [Fact]
    public async Task ListsNewestFirstWithUnreadCount()
    {
        var older = _store.Add(_me, TestData.T0.AddHours(-2));
        var newer = _store.Add(_me, TestData.T0.AddHours(-1), readAt: TestData.T0);
        _store.Add(Guid.NewGuid(), TestData.T0);

        var page = await List();

        Assert.Equal([newer.NotificationId, older.NotificationId], page.Items.Select(i => i.NotificationId));
        Assert.Equal((2, 1), (page.Total, page.UnreadCount));
    }

    [Fact]
    public async Task UnreadOnlyHidesReadNotifications()
    {
        var unread = _store.Add(_me, TestData.T0);
        _store.Add(_me, TestData.T0, readAt: TestData.T0);

        Assert.Equal(unread.NotificationId, Assert.Single((await List(unreadOnly: true)).Items).NotificationId);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task InvalidPageIsRejected(int page, int size)
    {
        var error = await Assert.ThrowsAsync<AdminFault>(() => List(page: page, size: size));

        Assert.Equal((400, "INVALID_PAGINATION"), (error.Status, error.Code));
    }
}
