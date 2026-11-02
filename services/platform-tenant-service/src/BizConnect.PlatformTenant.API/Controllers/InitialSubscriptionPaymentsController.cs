using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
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
        await mediator.Send(new CQRS.InitialSubscriptionPayments.Commands.Cancel.CancelCommand(registrationId, request.SubscriptionId), ct);
        return NoContent();
    }

    [HttpGet("invoice")]
    public Task<JsonElement> Invoice(Guid registrationId, CancellationToken ct) => mediator.Send(new CQRS.InitialSubscriptionPayments.Queries.Invoice.InvoiceQuery(registrationId), ct);
    [HttpPost("payment-intents")]
    public Task<JsonElement> Pay(Guid registrationId, InitialPaymentRequest request, CancellationToken ct) => mediator.Send(new CQRS.InitialSubscriptionPayments.Commands.Pay.PayCommand(registrationId, request.ClientRequestId, request.ReturnOrigin, request.ReturnPath), ct);
    [HttpPost("payment-intents/{intentId:guid}/refresh")]
    public Task<JsonElement> Refresh(Guid registrationId, Guid intentId, CancellationToken ct) => mediator.Send(new CQRS.InitialSubscriptionPayments.Commands.Refresh.RefreshCommand(registrationId, intentId), ct);
}

public sealed record InitialCancellationRequest(Guid SubscriptionId);
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record InitialPaymentRequest(Guid ClientRequestId, string? ReturnOrigin = null, string? ReturnPath = null);
