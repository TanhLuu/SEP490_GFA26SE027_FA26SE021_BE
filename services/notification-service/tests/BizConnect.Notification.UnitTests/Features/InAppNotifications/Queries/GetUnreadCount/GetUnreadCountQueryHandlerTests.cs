using BizConnect.Notification.Application.Features.InAppNotifications.Queries.GetUnreadCount;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.InAppNotifications.Queries.GetUnreadCount;

public sealed class GetUnreadCountQueryHandlerTests
{
    [Fact]
    public async Task CountsOnlyMyUnreadNotifications()
    {
        var store = new FakeInAppNotificationStore();
        var me = Guid.NewGuid();
        store.Add(me, TestData.T0);
        store.Add(me, TestData.T0, readAt: TestData.T0);
        store.Add(Guid.NewGuid(), TestData.T0);

        Assert.Equal(1, await new GetUnreadCountQueryHandler(store).Handle(new(me), default));
    }
}
