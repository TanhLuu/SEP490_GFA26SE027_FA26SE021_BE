using System.Security.Claims;
using BizConnect.Notification.API.Security;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Application.InApp;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.Notification.API.Controllers;

/// <summary>The signed-in account's in-app inbox. The account comes from live IAM identity, never from the request.</summary>
[ApiController, Route("api/notifications/me"), Authorize(Policy = InAppProducerAuthorization.AccountPolicy), RequestSizeLimit(4096)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MyNotificationsController(InAppNotificationService notifications) : ControllerBase
{
    private Guid Account => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id != Guid.Empty
        ? id : throw new AdminFault(401, "UNAUTHENTICATED");

    [HttpGet]
    public Task<InAppNotificationPage> List(CancellationToken ct, [FromQuery] bool unreadOnly = false,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => notifications.ListAsync(Account, unreadOnly, page, pageSize, ct);

    [HttpGet("{notificationId:guid}")]
    public Task<InAppNotificationView> Get(Guid notificationId, CancellationToken ct) => notifications.GetAsync(Account, notificationId, ct);

    [HttpGet("unread-count")]
    public async Task<object> UnreadCount(CancellationToken ct) => new { unreadCount = await notifications.UnreadCountAsync(Account, ct) };

    [HttpPost("{notificationId:guid}/read")]
    public async Task<IActionResult> Read(Guid notificationId, CancellationToken ct)
    {
        await notifications.MarkReadAsync(Account, notificationId, ct);
        return NoContent();
    }

    [HttpPost("read-all")]
    public async Task<object> ReadAll(CancellationToken ct) => new { updated = await notifications.MarkAllReadAsync(Account, ct) };
}

/// <summary>Service-to-service producers only. Never routed for browser clients by the Gateway.</summary>
[ApiController, Route("api/internal/notifications/in-app"), ApiExplorerSettings(IgnoreApi = true)]
[Authorize(Policy = InAppProducerAuthorization.Policy), RequestSizeLimit(65536)]
public sealed class InternalInAppNotificationsController(InAppNotificationService notifications) : ControllerBase
{
    [HttpPost]
    public Task<InAppNotificationResult> Create(InAppNotificationRequest request, CancellationToken ct) =>
        notifications.CreateAsync(User.FindFirstValue("producer") ?? throw new AdminFault(403, "FORBIDDEN"), request, ct);
}
