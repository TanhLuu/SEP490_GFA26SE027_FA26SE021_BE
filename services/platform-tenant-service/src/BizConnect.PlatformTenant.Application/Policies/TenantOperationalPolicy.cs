using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantSubscriptions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;

namespace BizConnect.PlatformTenant.Application.Policies;
public sealed class TenantOperationalPolicy(ITenantPolicyStore store) : ITenantOperationalGate
{
    public Task EnsureAsync(Guid tenantId, DateTimeOffset now, CancellationToken ct) => EnsureAsync(tenantId, now, false, ct);

    public Task EnsureReadableAsync(Guid tenantId, DateTimeOffset now, CancellationToken ct) => EnsureAsync(tenantId, now, true, ct);

    private async Task EnsureAsync(Guid tenantId, DateTimeOffset now, bool reading, CancellationToken ct)
    {
        var tenant = await store.TenantAsync(tenantId, ct) ?? throw new NotFoundException("Tenant was not found.");
        if (reading && tenant.Status == TenantStatus.SUSPENDED)
            return;
        if (tenant.Status != TenantStatus.ACTIVE)
            throw new ConflictException("Tenant must be ACTIVE for operational access.");
        var terms = await store.TermsAsync(tenantId, true, ct);
        if (CurrentSubscriptionResolver.Resolve(terms, now)is null)
            throw new ForbiddenException("A current effective ACTIVE subscription is required for operational access.");
    }
}
