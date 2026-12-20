using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.InAppNotifications.Commands.DeleteAllNotifications;
using BizConnect.Notification.UnitTests.Common;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.InAppNotifications.Commands.DeleteAllNotifications;

/// <summary>Deletes only notifications up to the cutoff for the caller account and rejects invalid future cutoffs.</summary>
[Trait("Scope", "Core")]
public sealed class DeleteAllNotificationsCommandHandlerTests
{
    [Trait("Type", "N")]
    [Fact]
    public async Task DeletesReadAndUnreadForTheAccountBeforeTheCutoff_AndRepeatingDoesNotDeleteNewArrivals()
    {
        // Arrange
        var store = new FakeInAppNotificationStore();
        var account = Guid.NewGuid();
        var other = Guid.NewGuid();
        var now = TestData.T0;
        var before = now.AddMinutes(-1);
        var old = now.AddMinutes(-2);
        store.Add(account, old);
        store.Add(account, old, old);
        store.Add(account, now);
        store.Add(other, old);
        var handler = new DeleteAllNotificationsCommandHandler(store, new FakeInAppPublisher(), new TestClock(now));

        // Act & Assert: deletes both read and unread before cutoff; retry deletes nothing newer or belonging to others.
        Assert.Equal(2, await handler.Handle(new(account, before), default));
        Assert.Equal(0, await handler.Handle(new(account, before), default));
        Assert.Equal(now, Assert.Single(store.Rows, x => x.AccountId == account).View.CreatedAt);
        Assert.Single(store.Rows, x => x.AccountId == other);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task FutureCutoffIsRejectedWithoutDeleting()
    {
        // Arrange
        var store = new FakeInAppNotificationStore();
        var account = Guid.NewGuid();
        store.Add(account, TestData.T0);
        var handler = new DeleteAllNotificationsCommandHandler(store, new FakeInAppPublisher(), new TestClock(TestData.T0));

        // Act
        var error = await Assert.ThrowsAsync<AdminFault>(() => handler.Handle(new(account, TestData.T0.AddMinutes(1)), default));

        // Assert
        Assert.Equal((400, "INVALID_NOTIFICATION_DELETE_BEFORE"), (error.Status, error.Code));
        Assert.Single(store.Rows);
    }
}
