using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;
using static BizConnect.BillingPayment.Application.Common.BillingActor;

namespace BizConnect.BillingPayment.Application.Features.EventFeeRefunds.Queries.EventFeePayments;
public sealed class EventFeePaymentsQueryHandler(IEventFeeRefundStore store, IBillingServiceActor caller) : IRequestHandler<EventFeePaymentsQuery, IReadOnlyList<EventFeePaymentView>>
{
    public async Task<IReadOnlyList<EventFeePaymentView>> Handle(EventFeePaymentsQuery query, CancellationToken ct)
    {
        var request = query.Request;
        caller.EventFeeCaller(request.TenantId, "billing.event-fee.read");
        var registrations = request.RegistrationIds?.Distinct().ToArray() ?? [];
        Require(registrations.Length is > 0 and <= 500 && !registrations.Contains(Guid.Empty), 400, "INVALID_EVENT_FEE_PAYMENTS");
        // Only collected fees can be refunded; unpaid or voided invoices are left out.
        var invoices = (await store.EventFeeInvoicesAsync(request.TenantId, registrations, ct))
            .Where(i => i.Status == InvoiceStatus.PAID && i.PaidAmount > 0).ToArray();
        var refunds = (await store.ConfirmedAsync(invoices.Select(i => i.InvoiceId).ToArray(), ct)).ToDictionary(r => r.InvoiceId);
        return invoices.OrderBy(i => i.SourceId)
            .Select(i => new EventFeePaymentView(i.SourceId, i.InvoiceId, i.InvoiceNumber, i.Status, i.PaidAmount,
                refunds.TryGetValue(i.InvoiceId, out var refund) ? EventFeeRefundRules.View(refund) : null))
            .ToArray();
    }
}
