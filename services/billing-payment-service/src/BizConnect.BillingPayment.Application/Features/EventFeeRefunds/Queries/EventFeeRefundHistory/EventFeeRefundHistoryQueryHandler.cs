using BizConnect.BillingPayment.Application.Common;
using MediatR;
using static BizConnect.BillingPayment.Application.Common.BillingActor;

namespace BizConnect.BillingPayment.Application.Features.EventFeeRefunds.Queries.EventFeeRefundHistory;
public sealed class EventFeeRefundHistoryQueryHandler(IEventFeeRefundStore store, IBillingServiceActor caller) : IRequestHandler<EventFeeRefundHistoryQuery, IReadOnlyList<EventFeeRefundHistoryView>>
{
    public async Task<IReadOnlyList<EventFeeRefundHistoryView>> Handle(EventFeeRefundHistoryQuery query, CancellationToken ct)
    {
        var request = query.Request;
        caller.EventFeeCaller(request.TenantId, "billing.event-fee.read");
        Require(request.RegistrationId != Guid.Empty, 400, "INVALID_EVENT_FEE_REFUND");
        var rows = await store.EventFeeInvoicesAsync(request.TenantId, [request.RegistrationId], ct);
        Require(rows.Count <= 1, 409, "INVOICE_SOURCE_INVARIANT_VIOLATION");
        var invoice = rows.SingleOrDefault() ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
        return (await store.HistoryAsync(invoice.InvoiceId, ct)).Select(EventFeeRefundRules.History).ToArray();
    }
}
