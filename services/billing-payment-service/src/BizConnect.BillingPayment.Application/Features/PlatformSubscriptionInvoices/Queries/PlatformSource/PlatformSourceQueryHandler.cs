using BizConnect.BillingPayment.Application.Invoices;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Queries.PlatformSource;

public sealed class PlatformSourceQueryHandler(InvoiceService service)
    : IRequestHandler<PlatformSourceQuery, InvoiceDetail>
{
    public Task<InvoiceDetail> Handle(PlatformSourceQuery request, CancellationToken cancellationToken) =>
        service.PlatformSourceAsync(request.Source, request.Tenant, cancellationToken);
}
