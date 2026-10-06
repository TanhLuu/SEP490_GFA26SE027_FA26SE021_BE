using BizConnect.Notification.Application.EmailDelivery;
using MediatR;

namespace BizConnect.Notification.Application.Features.EmailDeliveries.Commands.DeliverEmail;

public sealed class DeliverEmailCommandHandler(IEmailDeliveryService delivery) : IRequestHandler<DeliverEmailCommand, EmailDeliveryResult>
{
    public Task<EmailDeliveryResult> Handle(DeliverEmailCommand request, CancellationToken cancellationToken)
        => delivery.DeliverEmailAsync(request.Request, cancellationToken);
}
