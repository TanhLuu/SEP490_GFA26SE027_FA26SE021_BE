using BizConnect.BillingPayment.Application.Invoices;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.Invoices.Commands.Issue;

public sealed class IssueCommandHandler(InvoiceService service)
    : IRequestHandler<IssueCommand, InvoiceResultV1>
{
    public Task<InvoiceResultV1> Handle(IssueCommand request, CancellationToken cancellationToken) =>
        service.ActAsync(request.Tenant, request.Id, request.Target, request.Request, cancellationToken);
}
