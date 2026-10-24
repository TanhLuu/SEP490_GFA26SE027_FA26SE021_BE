using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.GetRenewalPreview;

public sealed record GetRenewalPreviewQuery(Guid TenantId) : IQuery<SubscriptionRenewalPreviewResponse>;

public sealed class GetRenewalPreviewQueryHandler(SubscriptionService service)
    : IRequestHandler<GetRenewalPreviewQuery, SubscriptionRenewalPreviewResponse>
{
    public Task<SubscriptionRenewalPreviewResponse> Handle(GetRenewalPreviewQuery request, CancellationToken ct) =>
        service.GetRenewalPreviewAsync(request.TenantId, ct);
}
