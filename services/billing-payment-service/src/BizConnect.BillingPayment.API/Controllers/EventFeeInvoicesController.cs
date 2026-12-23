using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.API.Security;
using BizConnect.BillingPayment.Application.Features.EventFeeInvoices;
using BizConnect.BillingPayment.Application.Features.EventFeeRefunds;
using BizConnect.BillingPayment.Application.Features.EventFeeRefunds.Commands.RecordEventFeeRefund;
using BizConnect.BillingPayment.Application.Features.EventFeeRefunds.Commands.RevokeEventFeeRefund;
using BizConnect.BillingPayment.Application.Features.EventFeeRefunds.Queries.EventFeePayments;
using BizConnect.BillingPayment.Application.Features.EventFeeRefunds.Queries.EventFeeRefundHistory;
using BizConnect.BillingPayment.Application.Features.PayoutAccounts.Queries.GetTenantReceiving;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.BillingPayment.API.Controllers;
/// <summary>Event fees for Community & Event: invoice per paid registration, settlement read.</summary>
[ApiController, Authorize(AuthenticationSchemes = BillingServiceAuthentication.SchemeName)]
[Route("api/internal/billing/event-fees"), RequestSizeLimit(524288)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class EventFeeInvoicesController(IMediator mediator, MediatR.IMediator payments, IBillingServiceActor caller) : ControllerBase
{
    [HttpPost("invoices")]
    public async Task<ActionResult<InvoiceResultV1>> Create(EventFeeInvoiceRequestV1 request, CancellationToken ct)
    {
        var outcome = await mediator.Send(new CreateEventFeeInvoiceCommand(request), ct);
        return outcome.Created ? StatusCode(201, outcome.Invoice) : Ok(outcome.Invoice);
    }

    public sealed record CancelFeesRequest(Guid TenantId, Guid OperationId, IReadOnlyList<Guid> RegistrationIds, bool KeepCollected = false);
    [HttpPost("cancel-unpaid")]
    public async Task<IActionResult> CancelUnpaid(CancelFeesRequest request, CancellationToken ct)
    {
        await payments.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentCancelEventFees.PaymentCancelEventFeesCommand(request.TenantId, request.OperationId, request.RegistrationIds, caller, request.KeepCollected), ct);
        return NoContent();
    }

    /// <summary>Invoices, collected amounts and external refunds of the registrations of a cancelled paid event.</summary>
    [HttpPost("payments/lookup")]
    public Task<IReadOnlyList<EventFeePaymentView>> Payments(EventFeePaymentsRequest request, CancellationToken ct) => mediator.Send(new EventFeePaymentsQuery(request), ct);

    /// <summary>The Association Admin's statement that a collected fee was paid back outside BizConnect.</summary>
    [HttpPost("refunds")]
    public Task<EventFeePaymentView> RecordRefund(EventFeeRefundRequest request, CancellationToken ct) => mediator.Send(new RecordEventFeeRefundCommand(request), ct);

    [HttpPost("refunds/revoke")]
    public Task<EventFeePaymentView> RevokeRefund(EventFeeRefundRevokeRequest request, CancellationToken ct) => mediator.Send(new RevokeEventFeeRefundCommand(request), ct);

    /// <summary>Every refund statement of one registration, withdrawn ones with their reason.</summary>
    [HttpPost("refunds/history")]
    public Task<IReadOnlyList<EventFeeRefundHistoryView>> RefundHistory(EventFeeRefundHistoryRequest request, CancellationToken ct) => mediator.Send(new EventFeeRefundHistoryQuery(request), ct);

    /// <summary>Whether the association can receive event fees now (approved account in use).</summary>
    [HttpGet("receiving")]
    public Task<TenantReceiving> Receiving([FromQuery] Guid tenantId, CancellationToken ct) => mediator.Send(new GetTenantReceivingQuery(InvoiceSourceType.EVENT_FEE, tenantId), ct);

    [HttpGet("invoices/by-source/{registrationId:guid}")]
    public async Task<InvoiceResultV1> BySource(Guid registrationId, [FromQuery] Guid tenantId, CancellationToken ct)
    {
        await payments.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentReconcileEventFee.PaymentReconcileEventFeeCommand(tenantId, registrationId, caller), ct);
        return await mediator.Send(new EventFeeInvoiceBySourceQuery(registrationId, tenantId), ct);
    }
}
