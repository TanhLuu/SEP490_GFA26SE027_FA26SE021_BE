using BizConnect.Notification.Application.Features.InAppNotifications.Commands.MarkAllNotificationsRead;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.InAppNotifications.Commands.MarkAllNotificationsRead;

public sealed class MarkAllNotificationsReadCommandHandlerTests
{
    private readonly FakeInAppNotificationStore _store = new();
    private readonly Guid _me = Guid.NewGuid();

    private Task<int> MarkAll() => new MarkAllNotificationsReadCommandHandler(_store, new TestClock(TestData.T0)).Handle(new(_me), default);

    [Fact]
    public async Task MarksOnlyMyUnreadNotifications()
    {
        _store.Add(_me, TestData.T0.AddHours(-2));
        _store.Add(_me, TestData.T0.AddHours(-1));
        _store.Add(_me, TestData.T0.AddHours(-3), readAt: TestData.T0.AddHours(-3));
        var other = Guid.NewGuid();
        _store.Add(other, TestData.T0.AddHours(-1));

        Assert.Equal(2, await MarkAll());
        Assert.All(_store.Rows.Where(r => r.AccountId == _me), r => Assert.NotNull(r.View.ReadAt));
        Assert.Null(_store.Rows.Single(r => r.AccountId == other).View.ReadAt);
    }

    [Fact]
    public async Task NothingUnreadMarksNothing() => Assert.Equal(0, await MarkAll());
}
