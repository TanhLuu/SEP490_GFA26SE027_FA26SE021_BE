using BizConnect.BillingPayment.Infrastructure.External;
using BizConnect.BillingPayment.Application.Features.PaymentChannels;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.BillingPayment.API.Controllers;
// Initial subscription payers can read the selected channel before their tenant is activated.
[ApiController, AllowAnonymous, Route("api/billing/platform-payment-channel")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PlatformPaymentChannelController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<PlatformPaymentChannelView> Get(CancellationToken ct) => mediator.Send(new GetPlatformPaymentChannelQuery(), ct);
}
