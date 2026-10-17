using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using MediatR;
using System.Text.Json;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Commands.Refresh;

public sealed record RefreshCommand(Guid RegistrationId, Guid IntentId) : ICommand<JsonElement>;

public sealed class RefreshCommandHandler(IInitialSubscriptionPayment service) : IRequestHandler<RefreshCommand, JsonElement>
{
    public Task<JsonElement> Handle(RefreshCommand request, CancellationToken cancellationToken) =>
        service.RefreshIntentAsync(request.RegistrationId, request.IntentId, cancellationToken);
}
