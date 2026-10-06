using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetById;

public sealed class GetByIdQueryHandler(SubscriptionService service)
    : IRequestHandler<GetByIdQuery, SubscriptionResponse>
{
    public Task<SubscriptionResponse> Handle(GetByIdQuery request, CancellationToken cancellationToken) =>
        service.GetAsync(request.TenantId, request.SubscriptionId, cancellationToken);
}
