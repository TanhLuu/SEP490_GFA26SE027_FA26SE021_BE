using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.Invoices;
using MediatR;
using CQRS = BizConnect.BillingPayment.Application.Features;
using BizConnect.BillingPayment.API.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.BillingPayment.API.Controllers;
[ApiController, Route("api/internal/billing/platform-subscription-invoices"), RequestSizeLimit(8192)]
[Authorize(AuthenticationSchemes = BillingServiceAuthentication.SchemeName)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PlatformSubscriptionInvoicesController(IMediator mediator) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<InvoiceResultV1>> Create(PlatformSubscriptionInvoiceRequestV1 request, CancellationToken ct)
    {
        var result = await mediator.Send(new CQRS.PlatformSubscriptionInvoices.Commands.Create.CreateCommand(request), ct);
        return StatusCode(result.Created ? 201 : 200, result.Invoice);
    }

    [HttpGet("by-source/{subscriptionId:guid}")]
    public Task<InvoiceDetail> Get(Guid subscriptionId, [FromQuery] Guid tenantId, CancellationToken ct) => mediator.Send(new CQRS.PlatformSubscriptionInvoices.Queries.Get.GetQuery(subscriptionId, tenantId), ct);
    [HttpPost("by-source/{subscriptionId:guid}/payment-intents")]
    public async Task<PaymentLaunch> Pay(Guid subscriptionId, [FromQuery] Guid tenantId, CreatePaymentIntent request, CancellationToken ct)
    {
        // The service-only source lookup prevents arbitrary invoice selection.
        var detail = await mediator.Send(new CQRS.PlatformSubscriptionInvoices.Queries.PlatformSource.PlatformSourceQuery(subscriptionId, tenantId), ct);
        return await mediator.Send(new CQRS.PlatformSubscriptionInvoices.Commands.CreatePlatform.CreatePlatformCommand(tenantId, subscriptionId, detail.Invoice.InvoiceId, request), ct);
    }

    [HttpPost("by-source/{subscriptionId:guid}/payment-intents/{intentId:guid}/refresh")]
    public async Task<PaymentIntentView> Refresh(Guid subscriptionId, Guid intentId, [FromQuery] Guid tenantId, CancellationToken ct)
    {
        var detail = await mediator.Send(new CQRS.PlatformSubscriptionInvoices.Queries.PlatformSource.PlatformSourceQuery(subscriptionId, tenantId), ct);
        return await mediator.Send(new CQRS.PlatformSubscriptionInvoices.Commands.Refresh.RefreshCommand(tenantId, subscriptionId, detail.Invoice.InvoiceId, intentId), ct);
    }

    [HttpPost("by-source/{subscriptionId:guid}/cancel")]
    public async Task<PaymentCancellationView> Cancel(Guid subscriptionId, [FromQuery] Guid tenantId, CancelPlatformPayment request, CancellationToken ct)
    {
        var detail = await mediator.Send(new CQRS.PlatformSubscriptionInvoices.Queries.PlatformSource.PlatformSourceQuery(subscriptionId, tenantId), ct);
        return await mediator.Send(new CQRS.PlatformSubscriptionInvoices.Commands.Cancel.CancelCommand(tenantId, subscriptionId, detail.Invoice.InvoiceId, request), ct);
    }
}
