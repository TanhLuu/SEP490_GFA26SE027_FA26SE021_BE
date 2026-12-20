using System.Security.Claims;
using BizConnect.Notification.API.Security;
using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.InAppNotifications;
using BizConnect.Notification.Application.Features.InAppNotifications.Commands.CreateInAppNotification;
using BizConnect.Notification.Application.Features.InAppNotifications.Commands.DeleteAllNotifications;
using BizConnect.Notification.Application.Features.InAppNotifications.Commands.MarkAllNotificationsRead;
using BizConnect.Notification.Application.Features.InAppNotifications.Commands.MarkNotificationRead;
using BizConnect.Notification.Application.Features.InAppNotifications.Queries.GetNotification;
using BizConnect.Notification.Application.Features.InAppNotifications.Queries.GetUnreadCount;
using BizConnect.Notification.Application.Features.InAppNotifications.Queries.ListNotifications;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.Notification.API.Controllers;

/// <summary>The signed-in account's in-app inbox. The account comes from live IAM identity, never from the request.</summary>
[ApiController, Route("api/notifications/me"), Authorize(Policy = InAppProducerAuthorization.AccountPolicy), RequestSizeLimit(4096)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MyNotificationsController(IMediator mediator) : ControllerBase
{
    private Guid Account => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id != Guid.Empty
        ? id : throw new AdminFault(401, "UNAUTHENTICATED");

    [HttpGet]
    public Task<InAppNotificationPage> List(CancellationToken ct, [FromQuery] bool unreadOnly = false,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => mediator.Send(new ListNotificationsQuery(Account, unreadOnly, page, pageSize), ct);

    [HttpGet("{notificationId:guid}")]
    public Task<InAppNotificationView> Get(Guid notificationId, CancellationToken ct) => mediator.Send(new GetNotificationQuery(Account, notificationId), ct);

    [HttpGet("unread-count")]
    public async Task<object> UnreadCount(CancellationToken ct) => new { unreadCount = await mediator.Send(new GetUnreadCountQuery(Account), ct) };

    [HttpPost("{notificationId:guid}/read")]
    public async Task<IActionResult> Read(Guid notificationId, CancellationToken ct)
    {
        await mediator.Send(new MarkNotificationReadCommand(Account, notificationId), ct);
        return NoContent();
    }

    [HttpPost("read-all")]
    public async Task<object> ReadAll(CancellationToken ct) => new { updated = await mediator.Send(new MarkAllNotificationsReadCommand(Account), ct) };

    [HttpDelete]
    public async Task<object> DeleteAll([FromQuery] DateTimeOffset before, CancellationToken ct) =>
        new { deleted = await mediator.Send(new DeleteAllNotificationsCommand(Account, before), ct) };
}

/// <summary>Service-to-service producers only. Never routed for browser clients by the Gateway.</summary>
[ApiController, Route("api/internal/notifications/in-app"), ApiExplorerSettings(IgnoreApi = true)]
[Authorize(Policy = InAppProducerAuthorization.Policy), RequestSizeLimit(65536)]
public sealed class InternalInAppNotificationsController(IMediator mediator) : ControllerBase
{
    [HttpPost]
    public Task<InAppNotificationResult> Create(InAppNotificationRequest request, CancellationToken ct) =>
        PlatformDeliveryAuthentication.Allows(User, request.TenantId)
            ? mediator.Send(new CreateInAppNotificationCommand(User.FindFirstValue("producer") ?? throw new AdminFault(403, "FORBIDDEN"), request), ct)
            : throw new AdminFault(403, "TENANT_SCOPE_MISMATCH");
}
