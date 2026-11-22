using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.InAppNotifications.Commands.MarkNotificationRead;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.InAppNotifications.Commands.MarkNotificationRead;

public sealed class MarkNotificationReadCommandHandlerTests
{
    private readonly FakeInAppNotificationStore _store = new();
    private readonly TestClock _clock = new(TestData.T0.AddHours(2));
    private readonly Guid _me = Guid.NewGuid();

    private Task Mark(Guid id) => new MarkNotificationReadCommandHandler(_store, _clock).Handle(new MarkNotificationReadCommand(_me, id), default);

    [Fact]
    public async Task MarksOwnNotificationRead()
    {
        var mine = _store.Add(_me, TestData.T0);

        await Mark(mine.NotificationId);

        Assert.Equal(_clock.Now, _store.Rows.Single().View.ReadAt);
    }
}
