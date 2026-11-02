using BizConnect.BillingPayment.Infrastructure.External;
using BizConnect.BillingPayment.Application.Features.PaymentChannels;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.BillingPayment.API.Controllers;
[ApiController, Authorize, Route("api/admin/billing/payment-channels")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminPaymentChannelsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<PaymentChannelView>> List(CancellationToken ct) => mediator.Send(new ListPaymentChannelsQuery(), ct);
    [HttpPost("{id:guid}/activate")]
    public Task<PaymentChannelView> Activate(Guid id, CancellationToken ct) => mediator.Send(new SetPaymentChannelCommand(id, true), ct);
    [HttpPost("{id:guid}/deactivate")]
    public Task<PaymentChannelView> Deactivate(Guid id, CancellationToken ct) => mediator.Send(new SetPaymentChannelCommand(id, false), ct);
}
