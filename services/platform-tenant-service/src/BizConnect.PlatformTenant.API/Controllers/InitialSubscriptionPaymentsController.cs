

using MediatR;
using CQRS = BizConnect.PlatformTenant.Application.Features;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;
[ApiController, Authorize, RequestSizeLimit(8192), Route("api/association-registrations/{registrationId:guid}/initial-billing")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InitialSubscriptionPaymentsController(IMediator mediator) : ControllerBase
{
    [HttpPost("cancel")]
    public async Task<IActionResult> Cancel(Guid registrationId, InitialCancellationRequest request, CancellationToken ct)
    {
        await mediator.Send(new CQRS.InitialSubscriptionPayments.Commands.CancelInitialPayment.CancelInitialPaymentCommand(registrationId, request.SubscriptionId), ct);
        return NoContent();
    }

    [HttpGet("invoice")]
    public Task<JsonElement> Invoice(Guid registrationId, CancellationToken ct) => mediator.Send(new CQRS.InitialSubscriptionPayments.Queries.GetInitialPaymentInvoice.GetInitialPaymentInvoiceQuery(registrationId), ct);
    [HttpPost("payment-intents")]
    public Task<JsonElement> Pay(Guid registrationId, InitialPaymentRequest request, CancellationToken ct) => mediator.Send(new CQRS.InitialSubscriptionPayments.Commands.CreateInitialPayment.CreateInitialPaymentCommand(registrationId, request.ClientRequestId, request.ReturnOrigin, request.ReturnPath), ct);
    [HttpPost("payment-intents/{intentId:guid}/refresh")]
    public Task<JsonElement> Refresh(Guid registrationId, Guid intentId, CancellationToken ct) => mediator.Send(new CQRS.InitialSubscriptionPayments.Commands.RefreshInitialPayment.RefreshInitialPaymentCommand(registrationId, intentId), ct);
}
