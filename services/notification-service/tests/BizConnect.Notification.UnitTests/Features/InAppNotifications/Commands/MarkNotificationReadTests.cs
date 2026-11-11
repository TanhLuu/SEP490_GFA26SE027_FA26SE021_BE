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

}
