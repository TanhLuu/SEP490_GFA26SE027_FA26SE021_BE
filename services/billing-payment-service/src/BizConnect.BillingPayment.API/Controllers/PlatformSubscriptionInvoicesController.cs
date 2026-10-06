using BizConnect.BillingPayment.API.Security;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Application.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.BillingPayment.API.Controllers;

[ApiController, Route("api/internal/billing/platform-subscription-invoices"), RequestSizeLimit(8192)]
[Authorize(AuthenticationSchemes = BillingServiceAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PlatformSubscriptionInvoicesController(InvoiceService invoices, PaymentService payments, BillingServiceActor caller) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<InvoiceResultV1>> Create(PlatformSubscriptionInvoiceRequestV1 request, CancellationToken ct)
    {
        var result = await invoices.CreatePlatformAsync(request, ct);
        return StatusCode(result.Created ? 201 : 200, result.Invoice);
    }
    [HttpGet("by-source/{subscriptionId:guid}")]
    public Task<InvoiceDetail> Get(Guid subscriptionId, [FromQuery] Guid tenantId, CancellationToken ct) =>
        invoices.PlatformSourceAsync(subscriptionId, tenantId, ct);
    [HttpPost("by-source/{subscriptionId:guid}/payment-intents")]
    public async Task<PaymentLaunch> Pay(Guid subscriptionId, [FromQuery] Guid tenantId, CreatePaymentIntent request, CancellationToken ct)
    {
        // The service-only source lookup prevents arbitrary invoice selection.
        var detail = await invoices.PlatformSourceAsync(subscriptionId, tenantId, ct);
        return await payments.CreatePlatformAsync(tenantId, subscriptionId, detail.Invoice.InvoiceId, request, caller, ct);
    }
}
