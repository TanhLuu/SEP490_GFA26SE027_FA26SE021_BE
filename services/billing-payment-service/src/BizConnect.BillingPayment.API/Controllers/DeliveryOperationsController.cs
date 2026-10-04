using BizConnect.BillingPayment.Application.Delivery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.BillingPayment.API.Controllers;
[ApiController, Authorize, Route("api/billing/operations"), RequestSizeLimit(1024)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DeliveryOperationsController(IEventRecovery recovery) : ControllerBase
{
    [HttpPost("outbox/{eventId:guid}/retry")]
    public async Task<IActionResult> Outbox(Guid eventId, CancellationToken ct)
    { await recovery.RetryOutboxAsync(eventId, ct); return NoContent(); }
    [HttpPost("inbox/{eventId:guid}/retry")]
    public async Task<IActionResult> Inbox(Guid eventId, CancellationToken ct)
    { await recovery.RetryInboxAsync(eventId, ct); return NoContent(); }
}
