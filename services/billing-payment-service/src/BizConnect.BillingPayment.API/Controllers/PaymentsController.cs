using System.Text.Json;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.BillingPayment.API.Controllers;

[ApiController, Authorize, Route("api/billing"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PaymentsController(PaymentService service) : ControllerBase
{
    [HttpPost("invoices/{invoiceId:guid}/payment-intents")]
    public Task<PaymentLaunch> Create(Guid invoiceId, CreatePaymentIntent request, CancellationToken ct) => service.CreateAsync(invoiceId, request, ct);
    [HttpGet("payment-intents/{id:guid}")]
    public Task<PaymentStatusView> Get(Guid id, CancellationToken ct) => service.GetAsync(id, ct);
    [HttpPost("payment-intents/{id:guid}/refresh")]
    public Task<PaymentIntentView> Refresh(Guid id, CancellationToken ct) => service.RefreshAsync(id, ct);
}

[ApiController, Route("api/billing/momo/ipn"), RequestSizeLimit(16384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MoMoIpnController(PaymentService service) : ControllerBase
{
    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Ipn(JsonElement payload, CancellationToken ct)
    {
        // MoMo authenticates by HMAC, never by user Bearer. Optional provider fields are not persisted.
        if (payload.ValueKind != JsonValueKind.Object ||
            payload.EnumerateObject().Select(x => x.Name.ToLowerInvariant()).Distinct().Count() != payload.EnumerateObject().Count())
            throw new BillingException(400, "INVALID_MOMO_IPN");
        if (payload.TryGetProperty("currency", out var currency) &&
            (currency.ValueKind != JsonValueKind.String || currency.GetString() != "VND"))
            throw new BillingException(409, "MOMO_RESULT_MISMATCH");
        MoMoIpn request;
        try { request = payload.Deserialize<MoMoIpn>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!; }
        catch (JsonException) { throw new BillingException(400, "INVALID_MOMO_IPN"); }
        await service.IpnAsync(request, ct); return NoContent();
    }
}
