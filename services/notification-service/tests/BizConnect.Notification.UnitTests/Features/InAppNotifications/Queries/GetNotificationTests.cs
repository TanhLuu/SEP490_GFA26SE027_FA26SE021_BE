using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.InAppNotifications;
using BizConnect.Notification.Application.Features.InAppNotifications.Queries.GetNotification;
using BizConnect.Notification.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.Notification.UnitTests.Features.InAppNotifications.Queries;

// FN-055-01 View notification list and details
public sealed class GetNotificationTests
{
    private readonly FakeInAppNotificationStore _store = new();
    private readonly Guid _me = Guid.NewGuid();

    private Task<InAppNotificationView> Get(Guid id) => new GetNotificationQueryHandler(_store).Handle(new GetNotificationQuery(_me, id), default);

}
