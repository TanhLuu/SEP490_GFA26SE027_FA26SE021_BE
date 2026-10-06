using BizConnect.BillingPayment.Application.Invoices;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Invoices.Queries.BySource;

public sealed class BySourceQueryHandler(InvoiceService service)
    : IRequestHandler<BySourceQuery, InvoiceDetail>
{
    public Task<InvoiceDetail> Handle(BySourceQuery request, CancellationToken cancellationToken) =>
        service.SourceAsync(request.Type, request.Source, request.Tenant, cancellationToken);
}
