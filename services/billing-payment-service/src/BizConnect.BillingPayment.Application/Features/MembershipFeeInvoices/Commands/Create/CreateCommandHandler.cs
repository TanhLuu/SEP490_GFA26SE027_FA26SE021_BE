using BizConnect.BillingPayment.Application.Invoices;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.MembershipFeeInvoices.Commands.Create;

public sealed class CreateCommandHandler(InvoiceService service)
    : IRequestHandler<CreateCommand, MembershipFeeInvoiceOutcome>
{
    public Task<MembershipFeeInvoiceOutcome> Handle(CreateCommand request, CancellationToken cancellationToken) =>
        service.CreateMembershipAsync(request.Request, cancellationToken);
}
