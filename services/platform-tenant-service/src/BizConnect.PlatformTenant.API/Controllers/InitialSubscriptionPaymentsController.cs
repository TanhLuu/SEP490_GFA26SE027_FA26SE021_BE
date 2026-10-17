using MediatR;
using CQRS = BizConnect.PlatformTenant.Application.Features;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController, Authorize, RequestSizeLimit(8192), Route("api/association-registrations/{registrationId:guid}/initial-billing")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InitialSubscriptionPaymentsController(IMediator mediator) : ControllerBase
{
    [HttpGet("invoice")]
    public Task<JsonElement> Invoice(Guid registrationId, CancellationToken ct) => mediator.Send(new CQRS.InitialSubscriptionPayments.Queries.Invoice.InvoiceQuery(registrationId), ct);
    [HttpPost("payment-intents")]
    public Task<JsonElement> Pay(Guid registrationId, InitialPaymentRequest request, CancellationToken ct) =>
        mediator.Send(new CQRS.InitialSubscriptionPayments.Commands.Pay.PayCommand(registrationId, request.ClientRequestId, request.ReturnOrigin), ct);
    [HttpPost("payment-intents/{intentId:guid}/refresh")]
    public Task<JsonElement> Refresh(Guid registrationId, Guid intentId, CancellationToken ct) =>
        mediator.Send(new CQRS.InitialSubscriptionPayments.Commands.Refresh.RefreshCommand(registrationId, intentId), ct);
}
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record InitialPaymentRequest(Guid ClientRequestId, string? ReturnOrigin = null);
