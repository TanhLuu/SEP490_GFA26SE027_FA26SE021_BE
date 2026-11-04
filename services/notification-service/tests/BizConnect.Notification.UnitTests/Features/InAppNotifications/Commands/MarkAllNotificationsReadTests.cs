using BizConnect.Notification.Application.Features.InAppNotifications.Commands.MarkAllNotificationsRead;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.InAppNotifications.Commands;

// FN-055-02 Mark one or all notifications as read
public sealed class MarkAllNotificationsReadTests
{
    private readonly FakeInAppNotificationStore _store = new();
    private readonly Guid _me = Guid.NewGuid();

    [Fact, UnitCase("FN-055-02", "UTCID03", "N", Pre = "Account has 2 unread and 1 read; another account has 1 unread", Input = "account id",
        Return = "2; own notifications all read, the other account's untouched")]
    public async Task FN055_02_UTCID03_MarksOnlyOwnUnreadNotifications()
    {
        _store.Add(_me, TestData.T0);
        _store.Add(_me, TestData.T0);
        _store.Add(_me, TestData.T0, readAt: TestData.T0);
        var other = Guid.NewGuid();
        _store.Add(other, TestData.T0);

        var count = await new MarkAllNotificationsReadCommandHandler(_store, new TestClock(TestData.T0.AddHours(1)))
            .Handle(new MarkAllNotificationsReadCommand(_me), default);

        Assert.Equal(2, count);
        Assert.Null(_store.Rows.Single(r => r.AccountId == other).View.ReadAt);
    }

    [Fact, UnitCase("FN-055-02", "UTCID06", "B", Pre = "Every notification of the account is already read", Input = "account id", Return = "0; nothing changes")]
    public async Task FN055_02_UTCID06_NothingUnreadMarksNothing()
    {
        _store.Add(_me, TestData.T0, readAt: TestData.T0);

        var count = await new MarkAllNotificationsReadCommandHandler(_store, new TestClock(TestData.T0.AddHours(1)))
            .Handle(new MarkAllNotificationsReadCommand(_me), default);

        Assert.Equal(0, count);
    }
}
