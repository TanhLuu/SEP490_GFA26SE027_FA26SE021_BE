using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.InAppNotifications.Commands.DeleteAllNotifications;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.InAppNotifications.Commands.DeleteAllNotifications;

public sealed class DeleteAllNotificationsCommandHandlerTests
{
    [Fact]
    public async Task DeletesReadAndUnreadForTheAccountBeforeTheCutoff_AndRepeatingDoesNotDeleteNewArrivals()
    {
        var store = new FakeInAppNotificationStore(); var account = Guid.NewGuid(); var other = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow; var before = now.AddMinutes(-1); var old = now.AddMinutes(-2);
        store.Add(account, old); store.Add(account, old, old); store.Add(account, now); store.Add(other, old);
        var handler = new DeleteAllNotificationsCommandHandler(store, new FakeInAppPublisher(), TimeProvider.System);
        Assert.Equal(2, await handler.Handle(new(account, before), default));
        Assert.Equal(0, await handler.Handle(new(account, before), default));
        Assert.Equal(now, Assert.Single(store.Rows, x => x.AccountId == account).View.CreatedAt);
        Assert.Single(store.Rows, x => x.AccountId == other);
    }
}
