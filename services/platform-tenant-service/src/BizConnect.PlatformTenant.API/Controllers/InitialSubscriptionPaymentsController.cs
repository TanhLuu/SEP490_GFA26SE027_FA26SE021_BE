using System.Text.Json;
using BizConnect.PlatformTenant.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController, Authorize, RequestSizeLimit(8192), Route("api/association-registrations/{registrationId:guid}/initial-billing")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InitialSubscriptionPaymentsController(IInitialSubscriptionPayment payments) : ControllerBase
{
    [HttpGet("invoice")]
    public Task<JsonElement> Invoice(Guid registrationId, CancellationToken ct) => payments.GetInvoiceAsync(registrationId, ct);
    [HttpPost("payment-intents")]
    public Task<JsonElement> Pay(Guid registrationId, InitialPaymentRequest request, CancellationToken ct) =>
        payments.CreateIntentAsync(registrationId, request.ClientRequestId, ct);
}
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record InitialPaymentRequest(Guid ClientRequestId);
