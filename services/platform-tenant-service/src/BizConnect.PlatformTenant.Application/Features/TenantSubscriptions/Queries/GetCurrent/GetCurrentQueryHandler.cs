using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetCurrent;

public sealed class GetCurrentQueryHandler(SubscriptionService service)
    : IRequestHandler<GetCurrentQuery, SubscriptionResponse>
{
    public Task<SubscriptionResponse> Handle(GetCurrentQuery request, CancellationToken cancellationToken) =>
        service.GetCurrentAsync(request.TenantId, cancellationToken);
}
