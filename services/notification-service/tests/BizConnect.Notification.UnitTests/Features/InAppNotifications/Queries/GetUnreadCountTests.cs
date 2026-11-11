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

}
