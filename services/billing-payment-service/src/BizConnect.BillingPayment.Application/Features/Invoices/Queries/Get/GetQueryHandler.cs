using BizConnect.BillingPayment.Application.Invoices;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Invoices.Queries.Get;

public sealed class GetQueryHandler(InvoiceService service)
    : IRequestHandler<GetQuery, InvoiceDetail>
{
    public Task<InvoiceDetail> Handle(GetQuery request, CancellationToken cancellationToken) =>
        service.GetAsync(request.Id, request.Tenant, cancellationToken);
}
