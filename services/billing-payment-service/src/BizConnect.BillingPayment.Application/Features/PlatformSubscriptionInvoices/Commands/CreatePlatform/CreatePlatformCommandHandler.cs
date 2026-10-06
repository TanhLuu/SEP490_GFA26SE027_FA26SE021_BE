using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Application.Payments;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.CreatePlatform;

public sealed class CreatePlatformCommandHandler(PaymentService service, BillingServiceActor caller)
    : IRequestHandler<CreatePlatformCommand, PaymentLaunch>
{
    public Task<PaymentLaunch> Handle(CreatePlatformCommand request, CancellationToken cancellationToken) =>
        service.CreatePlatformAsync(request.Tenant, request.Subscription, request.InvoiceId, request.Request, caller, cancellationToken);
}
