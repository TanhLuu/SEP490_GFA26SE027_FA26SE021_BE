using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Application.Payments;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.Cancel;

public sealed record CancelCommand(Guid Tenant, Guid Subscription, Guid InvoiceId, CancelPlatformPayment Request) : ICommand<PaymentCancellationView>;
public sealed class CancelCommandHandler(PaymentService service, BillingServiceActor caller) : IRequestHandler<CancelCommand, PaymentCancellationView>
{
    public Task<PaymentCancellationView> Handle(CancelCommand request, CancellationToken cancellationToken) =>
        service.CancelPlatformAsync(request.Tenant, request.Subscription, request.InvoiceId, request.Request, caller, cancellationToken);
}
