using BizConnect.BillingPayment.Application.Invoices;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Invoices.Commands.Void;

public sealed class VoidCommandHandler(InvoiceService service)
    : IRequestHandler<VoidCommand, InvoiceResultV1>
{
    public Task<InvoiceResultV1> Handle(VoidCommand request, CancellationToken cancellationToken) =>
        service.ActAsync(request.Tenant, request.Id, request.Target, request.Request, cancellationToken);
}
