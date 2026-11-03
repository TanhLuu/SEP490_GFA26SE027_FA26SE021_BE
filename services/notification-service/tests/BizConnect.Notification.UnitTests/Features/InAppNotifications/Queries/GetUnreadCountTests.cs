using BizConnect.Notification.Application.Features.InAppNotifications.Queries.GetUnreadCount;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.InAppNotifications.Queries;

// FN-055-01 View notification list and details
public sealed class GetUnreadCountTests
{
    private readonly FakeInAppNotificationStore _store = new();
    private readonly Guid _me = Guid.NewGuid();

    [Fact, UnitCase("FN-055-01", "UTCID06", "N", Pre = "Account has 2 unread and 1 read; another account has 1 unread",
        Input = "account id", Return = "2")]
    public async Task FN055_01_UTCID06_CountsOnlyOwnUnreadNotifications()
    {
        _store.Add(_me, TestData.T0);
        _store.Add(_me, TestData.T0);
        _store.Add(_me, TestData.T0, readAt: TestData.T0);
        _store.Add(Guid.NewGuid(), TestData.T0);

        Assert.Equal(2, await new GetUnreadCountQueryHandler(_store).Handle(new GetUnreadCountQuery(_me), default));
    }
}
