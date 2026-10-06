using MediatR;
using CQRS = BizConnect.BillingPayment.Application.Features;
using BizConnect.BillingPayment.Application.Delivery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.BillingPayment.API.Controllers;
[ApiController, Authorize, Route("api/billing/operations"), RequestSizeLimit(1024)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DeliveryOperationsController(IMediator mediator) : ControllerBase
{
    [HttpPost("outbox/{eventId:guid}/retry")]
    public async Task<IActionResult> Outbox(Guid eventId, CancellationToken ct)
    { await mediator.Send(new CQRS.DeliveryOperations.Commands.Outbox.OutboxCommand(eventId), ct); return NoContent(); }
    [HttpPost("inbox/{eventId:guid}/retry")]
    public async Task<IActionResult> Inbox(Guid eventId, CancellationToken ct)
    { await mediator.Send(new CQRS.DeliveryOperations.Commands.Inbox.InboxCommand(eventId), ct); return NoContent(); }
}
