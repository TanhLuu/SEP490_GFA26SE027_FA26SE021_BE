using BizConnect.PlatformTenant.Application.Abstractions;
using MediatR;
using System.Text.Json;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Commands.Pay;

public sealed class PayCommandHandler(IInitialSubscriptionPayment service)
    : IRequestHandler<PayCommand, JsonElement>
{
    public Task<JsonElement> Handle(PayCommand request, CancellationToken cancellationToken) =>
        service.CreateIntentAsync(request.RegistrationId, request.ClientRequestId, cancellationToken, request.ReturnOrigin, request.ReturnPath);
}
