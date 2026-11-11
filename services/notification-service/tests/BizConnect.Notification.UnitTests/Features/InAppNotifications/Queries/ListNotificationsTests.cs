using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.InAppNotifications;
using BizConnect.Notification.Application.Features.InAppNotifications.Queries.ListNotifications;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.InAppNotifications.Queries;

// FN-055-01 View notification list and details
public sealed class ListNotificationsTests
{
    private readonly FakeInAppNotificationStore _store = new();
    private readonly Guid _me = Guid.NewGuid();

    private Task<InAppNotificationPage> List(bool unreadOnly = false, int page = 1, int pageSize = 20) =>
        new ListNotificationsQueryHandler(_store).Handle(new ListNotificationsQuery(_me, unreadOnly, page, pageSize), default);

}
