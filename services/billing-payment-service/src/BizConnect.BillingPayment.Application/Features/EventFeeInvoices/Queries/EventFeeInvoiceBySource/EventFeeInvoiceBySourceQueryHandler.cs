using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;
using static BizConnect.BillingPayment.Application.Common.BillingActor;

namespace BizConnect.BillingPayment.Application.Features.EventFeeInvoices.Queries.EventFeeInvoiceBySource;
public sealed class EventFeeInvoiceBySourceQueryHandler(IInvoiceSourceStore store, IBillingServiceActor caller) : IRequestHandler<EventFeeInvoiceBySourceQuery, InvoiceResultV1>
{
    public async Task<InvoiceResultV1> Handle(EventFeeInvoiceBySourceQuery request, CancellationToken ct)
    {
        var registration = request.Registration;
        var tenant = request.Tenant;
        caller.EventFeeCaller(tenant, "billing.event-fee.read");
        Require(registration != Guid.Empty, 400, "INVALID_SOURCE_ID");
        var rows = await store.BySourceAsync(InvoiceSourceType.EVENT_FEE, registration, tenant, ct);
        Require(rows.Count <= 1, 409, "INVOICE_SOURCE_INVARIANT_VIOLATION");
        return InvoiceUseCaseRules.View(rows.SingleOrDefault() ?? throw new BillingException(404, "INVOICE_NOT_FOUND"));
    }
}
