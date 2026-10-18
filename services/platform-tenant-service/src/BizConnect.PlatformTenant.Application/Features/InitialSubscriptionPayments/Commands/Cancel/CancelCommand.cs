using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Commands.Cancel;

public sealed record CancelCommand(Guid RegistrationId, Guid SubscriptionId) : ICommand<bool>;

public sealed class CancelCommandHandler(IInitialSubscriptionPayment payments) : IRequestHandler<CancelCommand, bool>
{
    public async Task<bool> Handle(CancelCommand request, CancellationToken ct)
    {
        await payments.CancelAsync(request.RegistrationId, request.SubscriptionId, ct);
        return true;
    }
}
