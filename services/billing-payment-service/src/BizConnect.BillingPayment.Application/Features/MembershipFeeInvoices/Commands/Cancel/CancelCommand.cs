using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Application.Payments;
using MediatR;
namespace BizConnect.BillingPayment.Application.Features.MembershipFeeInvoices.Commands.Cancel;
public sealed record CancelCommand(Guid Tenant, Guid Source, Guid Company, Guid InvoiceId, CancelPlatformPayment Request) : ICommand<PaymentCancellationView>;
public sealed class CancelCommandHandler(PaymentService service, BillingServiceActor caller) : IRequestHandler<CancelCommand, PaymentCancellationView>
{
    public Task<PaymentCancellationView> Handle(CancelCommand request, CancellationToken ct) =>
        service.CancelMembershipAsync(request.Tenant, request.Source, request.Company, request.InvoiceId, request.Request, caller, ct);
}
