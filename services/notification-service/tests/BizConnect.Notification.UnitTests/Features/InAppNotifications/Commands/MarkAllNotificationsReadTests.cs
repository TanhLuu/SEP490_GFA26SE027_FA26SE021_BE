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

}
