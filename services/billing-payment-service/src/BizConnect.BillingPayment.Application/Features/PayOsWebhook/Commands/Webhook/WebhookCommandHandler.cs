using BizConnect.BillingPayment.Application.Payments;
using MediatR;

namespace BizConnect.BillingPayment.Application.Features.PayOsWebhook.Commands.Webhook;

public sealed class WebhookCommandHandler(PaymentService service) : IRequestHandler<WebhookCommand, Unit>
{
    public async Task<Unit> Handle(WebhookCommand request, CancellationToken cancellationToken)
    {
        await service.PayOsWebhookAsync(request.Data, request.Signature, cancellationToken);
        return Unit.Value;
    }
}
