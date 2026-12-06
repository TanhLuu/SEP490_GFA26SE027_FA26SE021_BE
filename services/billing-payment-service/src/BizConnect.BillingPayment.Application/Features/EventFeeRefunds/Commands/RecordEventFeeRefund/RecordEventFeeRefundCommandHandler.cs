using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;
using static BizConnect.BillingPayment.Application.Common.BillingActor;

namespace BizConnect.BillingPayment.Application.Features.EventFeeRefunds.Commands.RecordEventFeeRefund;
public sealed class RecordEventFeeRefundCommandHandler(IEventFeeRefundStore store, IBillingServiceActor caller, TimeProvider clock) : IRequestHandler<RecordEventFeeRefundCommand, EventFeePaymentView>
{
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);

    public async Task<EventFeePaymentView> Handle(RecordEventFeeRefundCommand command, CancellationToken ct)
    {
        var request = command.Request;
        // Community checks that the caller is the Association Admin and that the event was cancelled.
        caller.EventFeeCaller(request.TenantId, "billing.event-fee.create");
        var note = EventFeeRefundRules.Text(request.Note);
        Require(request.RegistrationId != Guid.Empty && request.AccountId != Guid.Empty, 400, "INVALID_EVENT_FEE_REFUND");
        // The bank reference is what the company checks against its statement.
        Require(note is not null, 400, "EVENT_FEE_REFUND_REFERENCE_REQUIRED");
        Require(note!.Length <= EventFeeRefundRules.NoteMaxLength, 400, "INVALID_EVENT_FEE_REFUND_NOTE");
        var now = clock.GetUtcNow();
        Require(request.RefundedOn <= DateOnly.FromDateTime(now.ToOffset(Vietnam).DateTime), 400, "INVALID_EVENT_FEE_REFUND_DATE");
        var invoice = await CollectedInvoiceAsync(request.TenantId, request.RegistrationId, ct);
        Require(invoice.PaidAt is null || request.RefundedOn >= DateOnly.FromDateTime(invoice.PaidAt.Value.ToOffset(Vietnam).DateTime), 400, "INVALID_EVENT_FEE_REFUND_DATE");
        var refund = await store.InInvoiceLockAsync(invoice.InvoiceId, async () =>
        {
            Require(await store.ConfirmedForUpdateAsync(invoice.InvoiceId, ct) is null, 409, "EVENT_FEE_REFUND_ALREADY_RECORDED");
            var row = new EventFeeRefund
            {
                EventFeeRefundId = Guid.NewGuid(),
                InvoiceId = invoice.InvoiceId,
                TenantId = request.TenantId,
                RegistrationId = request.RegistrationId,
                Amount = invoice.PaidAmount,
                RefundedOn = request.RefundedOn,
                Note = note,
                Status = ExternalRefundStatus.CONFIRMED,
                ConfirmedBy = request.AccountId,
                ConfirmedAt = now
            };
            store.Add(row);
            await store.SaveAsync(ct);
            return row;
        }, ct);
        return new(request.RegistrationId, invoice.InvoiceId, invoice.InvoiceNumber, invoice.Status, invoice.PaidAmount, EventFeeRefundRules.View(refund));
    }

    private async Task<Invoice> CollectedInvoiceAsync(Guid tenant, Guid registration, CancellationToken ct)
    {
        var rows = await store.EventFeeInvoicesAsync(tenant, [registration], ct);
        Require(rows.Count <= 1, 409, "INVOICE_SOURCE_INVARIANT_VIOLATION");
        var invoice = rows.SingleOrDefault() ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
        Require(invoice.PayerType == PayerType.COMPANY && invoice.PayeeType == PayeeType.TENANT && invoice.PayeeId == tenant, 409, "EVENT_INVOICE_SOURCE_MISMATCH");
        Require(invoice.Status == InvoiceStatus.PAID && invoice.PaidAmount > 0, 409, "EVENT_FEE_NOT_COLLECTED");
        return invoice;
    }
}
