using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;
using static BizConnect.BillingPayment.Application.Common.BillingActor;

namespace BizConnect.BillingPayment.Application.Features.EventFeeRefunds.Commands.RevokeEventFeeRefund;
public sealed class RevokeEventFeeRefundCommandHandler(IEventFeeRefundStore store, IBillingServiceActor caller, TimeProvider clock) : IRequestHandler<RevokeEventFeeRefundCommand, EventFeePaymentView>
{
    public async Task<EventFeePaymentView> Handle(RevokeEventFeeRefundCommand command, CancellationToken ct)
    {
        var request = command.Request;
        caller.EventFeeCaller(request.TenantId, "billing.event-fee.create");
        var reason = EventFeeRefundRules.Text(request.Reason);
        Require(request.RegistrationId != Guid.Empty && request.AccountId != Guid.Empty, 400, "INVALID_EVENT_FEE_REFUND");
        Require(request.EventFeeRefundId != Guid.Empty, 400, "INVALID_EVENT_FEE_REFUND_ID");
        Require(reason is not null && reason.Length <= EventFeeRefundRules.NoteMaxLength, 400, "EVENT_FEE_REFUND_REASON_REQUIRED");
        var rows = await store.EventFeeInvoicesAsync(request.TenantId, [request.RegistrationId], ct);
        Require(rows.Count <= 1, 409, "INVOICE_SOURCE_INVARIANT_VIOLATION");
        var invoice = rows.SingleOrDefault() ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
        await store.InInvoiceLockAsync(invoice.InvoiceId, async () =>
        {
            var refund = await store.ConfirmedForUpdateAsync(invoice.InvoiceId, ct) ?? throw new BillingException(409, "EVENT_FEE_REFUND_CHANGED");
            Require(refund.EventFeeRefundId == request.EventFeeRefundId, 409, "EVENT_FEE_REFUND_CHANGED");
            refund.Status = ExternalRefundStatus.REVOKED;
            refund.RevokedBy = request.AccountId;
            refund.RevokedAt = clock.GetUtcNow();
            refund.RevokeReason = reason;
            await store.SaveAsync(ct);
            return true;
        }, ct);
        return new(request.RegistrationId, invoice.InvoiceId, invoice.InvoiceNumber, invoice.Status, invoice.PaidAmount, null);
    }
}
