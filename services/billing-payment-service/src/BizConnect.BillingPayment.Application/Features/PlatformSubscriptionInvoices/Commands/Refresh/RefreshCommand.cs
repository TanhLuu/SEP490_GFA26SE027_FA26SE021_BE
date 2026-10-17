using BizConnect.BillingPayment.Application.Abstractions.Messaging;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Application.Payments;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.Refresh;

public sealed record RefreshCommand(Guid Tenant, Guid Subscription, Guid InvoiceId, Guid IntentId) : ICommand<PaymentIntentView>;

public sealed class RefreshCommandHandler(PaymentService service, BillingServiceActor caller) : IRequestHandler<RefreshCommand, PaymentIntentView>
{
    public Task<PaymentIntentView> Handle(RefreshCommand request, CancellationToken cancellationToken) =>
        service.RefreshPlatformAsync(request.Tenant, request.Subscription, request.InvoiceId, request.IntentId, caller, cancellationToken);
}
