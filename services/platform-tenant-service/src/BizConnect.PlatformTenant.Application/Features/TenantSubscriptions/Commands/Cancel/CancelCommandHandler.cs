using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.Cancel;

public sealed class CancelCommandHandler(SubscriptionService service)
    : IRequestHandler<CancelCommand, SubscriptionResponse>
{
    public Task<SubscriptionResponse> Handle(CancelCommand request, CancellationToken cancellationToken) =>
        service.CancelAsync(request.TenantId, request.SubscriptionId, request.Request, cancellationToken);
}
