using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.InAppNotifications;
using BizConnect.Notification.Application.Features.InAppNotifications.Queries.GetNotification;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.InAppNotifications.Queries.GetNotification;

public sealed class GetNotificationQueryHandlerTests
{
    private readonly FakeInAppNotificationStore _store = new();
    private readonly Guid _me = Guid.NewGuid();

    private Task<InAppNotificationView> Get(Guid id) => new GetNotificationQueryHandler(_store).Handle(new GetNotificationQuery(_me, id), default);

    [Fact]
    public async Task ShowsOwnNotification()
    {
        var mine = _store.Add(_me, TestData.T0);

        Assert.Equal(mine.NotificationId, (await Get(mine.NotificationId)).NotificationId);
    }

    [Fact]
    public async Task AnotherAccountsNotificationIsNotFound()
    {
        var theirs = _store.Add(Guid.NewGuid(), TestData.T0);

        var error = await Assert.ThrowsAsync<AdminFault>(() => Get(theirs.NotificationId));

        Assert.Equal((404, "NOTIFICATION_NOT_FOUND"), (error.Status, error.Code));
    }
}
