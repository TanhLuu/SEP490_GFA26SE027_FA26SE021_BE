using BizConnect.BillingPayment.Application.Invoices;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Invoices.Commands.MarkOverdue;

public sealed class MarkOverdueCommandHandler(InvoiceService service)
    : IRequestHandler<MarkOverdueCommand, InvoiceResultV1>
{
    public Task<InvoiceResultV1> Handle(MarkOverdueCommand request, CancellationToken cancellationToken) =>
        service.ActAsync(request.Tenant, request.Id, request.Target, request.Request, cancellationToken);
}
