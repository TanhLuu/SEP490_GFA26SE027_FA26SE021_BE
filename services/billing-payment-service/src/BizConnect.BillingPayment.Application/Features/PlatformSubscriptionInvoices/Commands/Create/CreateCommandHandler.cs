using BizConnect.BillingPayment.Application.Invoices;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.Create;

public sealed class CreateCommandHandler(InvoiceService service)
    : IRequestHandler<CreateCommand, MembershipFeeInvoiceOutcome>
{
    public Task<MembershipFeeInvoiceOutcome> Handle(CreateCommand request, CancellationToken cancellationToken) =>
        service.CreatePlatformAsync(request.Request, cancellationToken);
}
