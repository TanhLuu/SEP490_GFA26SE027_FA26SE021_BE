using BizConnect.BillingPayment.Application.Features.FinancialLifecycle;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Common;
using MediatR;
using CQRS = BizConnect.BillingPayment.Application.Features;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.BillingPayment.API.Controllers;
[ApiController, Authorize, Route("api/billing"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PaymentsController(IMediator mediator) : ControllerBase
{
    [HttpGet("invoices/{invoiceId:guid}/payment-attempts")]
    public Task<IReadOnlyList<PaymentAttemptView>> PaymentAttempts(Guid invoiceId, CancellationToken ct) => mediator.Send(new CQRS.FinancialLifecycle.Queries.PaymentAttempts.PaymentAttemptsQuery(invoiceId), ct);
    [HttpGet("invoices/{invoiceId:guid}/receipt")]
    public Task<ReceiptView> Receipt(Guid invoiceId, CancellationToken ct) => mediator.Send(new CQRS.FinancialLifecycle.Queries.InvoiceReceipt.InvoiceReceiptQuery(invoiceId), ct);
    [HttpGet("invoices/{invoiceId:guid}/checkout-summary")]
    public Task<InvoiceCheckoutSummary> Summary(Guid invoiceId, CancellationToken ct) => mediator.Send(new CQRS.Payments.Queries.CheckoutSummary.CheckoutSummaryQuery(invoiceId), ct);
    [HttpPost("invoices/{invoiceId:guid}/payment-intents")]
    public Task<PaymentLaunch> Create(Guid invoiceId, CreatePaymentIntent request, CancellationToken ct) => mediator.Send(new CQRS.Payments.Commands.Create.CreateCommand(invoiceId, request), ct);
    [HttpGet("payment-intents/{id:guid}")]
    public Task<PaymentStatusView> Get(Guid id, CancellationToken ct) => mediator.Send(new CQRS.Payments.Queries.Get.GetQuery(id), ct);
    [HttpPost("payment-intents/{id:guid}/refresh")]
    public Task<PaymentIntentView> Refresh(Guid id, CancellationToken ct) => mediator.Send(new CQRS.Payments.Commands.Refresh.RefreshCommand(id), ct);
}

[ApiController, Route("api/billing/payos/webhook"), RequestSizeLimit(16384)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PayOsWebhookController(IMediator mediator, ILogger<PayOsWebhookController> logger) : ControllerBase
{
    /// <summary>
    /// PayOS authenticates by HMAC over `data`, never by user Bearer. The notification only triggers settlement:
    /// the payment state is re-read from PayOS. PayOS requires a 2xx answer, including for its URL check.
    /// </summary>
    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Webhook(JsonElement payload, CancellationToken ct)
    {
        if (payload.ValueKind != JsonValueKind.Object || !payload.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object || !payload.TryGetProperty("signature", out var signature) || signature.ValueKind != JsonValueKind.String)
            throw new BillingException(400, "INVALID_PAYOS_WEBHOOK");
        // Order code only: never log the signed payload, signature or bank details.
        var order = data.TryGetProperty("orderCode", out var code) ? code.ToString() : "?";
        logger.LogInformation("PayOS webhook received for order {OrderCode}", order);
        await mediator.Send(new CQRS.PayOsWebhook.Commands.Webhook.WebhookCommand(data.Clone(), signature.GetString()!), ct);
        logger.LogInformation("PayOS webhook for order {OrderCode} accepted", order);
        return Ok(new { success = true });
    }
}
