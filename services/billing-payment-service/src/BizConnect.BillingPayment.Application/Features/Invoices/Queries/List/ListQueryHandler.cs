using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Invoices;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Invoices.Queries.List;

public sealed class ListQueryHandler(InvoiceService service)
    : IRequestHandler<ListQuery, Page<InvoiceResultV1>>
{
    public Task<Page<InvoiceResultV1>> Handle(ListQuery request, CancellationToken cancellationToken) =>
        service.ListAsync(request.Query, cancellationToken);
}
