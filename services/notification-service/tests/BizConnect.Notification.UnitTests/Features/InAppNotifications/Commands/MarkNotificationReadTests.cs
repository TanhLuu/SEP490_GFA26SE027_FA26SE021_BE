using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.InAppNotifications.Commands.MarkNotificationRead;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.InAppNotifications.Commands;

// FN-055-02 Mark one or all notifications as read
public sealed class MarkNotificationReadTests
{
    private readonly FakeInAppNotificationStore _store = new();
    private readonly TestClock _clock = new(TestData.T0.AddHours(2));
    private readonly Guid _me = Guid.NewGuid();

    private Task Mark(Guid id) => new MarkNotificationReadCommandHandler(_store, _clock).Handle(new MarkNotificationReadCommand(_me, id), default);

    [Fact, UnitCase("FN-055-02", "UTCID01", "N", Pre = "Own unread notification", Input = "notification id", Return = "Read at the current time")]
    public async Task FN055_02_UTCID01_MarksOwnNotificationRead()
    {
        var mine = _store.Add(_me, TestData.T0);

        await Mark(mine.NotificationId);

        Assert.Equal(_clock.Now, _store.Rows.Single().View.ReadAt);
    }

    [Fact, UnitCase("FN-055-02", "UTCID02", "A", Pre = "Notification belongs to another account", Input = "that notification id",
        Return = "Nothing changes", Exception = "AdminFault 404 NOTIFICATION_NOT_FOUND")]
    public async Task FN055_02_UTCID02_AnotherAccountsNotificationIsNotFound()
    {
        var theirs = _store.Add(Guid.NewGuid(), TestData.T0);

        var error = await Assert.ThrowsAsync<AdminFault>(() => Mark(theirs.NotificationId));

        Assert.Equal((404, "NOTIFICATION_NOT_FOUND"), (error.Status, error.Code));
        Assert.Null(_store.Rows.Single().View.ReadAt);
    }

    [Fact, UnitCase("FN-055-02", "UTCID05", "A", Pre = "No notification with this id", Input = "random notification id", Return = "Nothing changes", Exception = "AdminFault 404 NOTIFICATION_NOT_FOUND")]
    public async Task FN055_02_UTCID05_UnknownNotificationIsNotFound()
    {
        var error = await Assert.ThrowsAsync<AdminFault>(() => Mark(Guid.NewGuid()));

        Assert.Equal((404, "NOTIFICATION_NOT_FOUND"), (error.Status, error.Code));
    }
}
