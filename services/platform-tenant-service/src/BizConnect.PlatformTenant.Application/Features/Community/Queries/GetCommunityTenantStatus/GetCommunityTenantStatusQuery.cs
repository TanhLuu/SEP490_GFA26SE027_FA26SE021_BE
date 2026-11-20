using MediatR;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Features.Community.Queries;

public sealed record CommunityTenantStatus(Guid TenantId, string TenantStatus, DateTimeOffset EvaluatedAt, DateTimeOffset ValidUntil);
public sealed record GetCommunityTenantStatusQuery(Guid TenantId) : IRequest<CommunityTenantStatus>;

/// <summary>Public content needs the current tenant status, not a subscription/quota calculation.</summary>
public sealed class GetCommunityTenantStatusQueryHandler(ITenantPolicyStore store, TimeProvider clock)
    : IRequestHandler<GetCommunityTenantStatusQuery, CommunityTenantStatus>
{
    public async Task<CommunityTenantStatus> Handle(GetCommunityTenantStatusQuery request, CancellationToken ct)
    {
        var tenant = await store.TenantAsync(request.TenantId, ct);
        var at = clock.GetUtcNow();
        return new(request.TenantId, tenant?.Status.ToString() ?? "NOT_FOUND", at, at.AddSeconds(10));
    }
}
