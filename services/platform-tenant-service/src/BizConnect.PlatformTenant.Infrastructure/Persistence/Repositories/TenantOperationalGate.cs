using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class TenantOperationalGate(PlatformTenantDbContext db) : ITenantOperationalGate
{
    public async Task EnsureAsync(Guid tenantId, DateTimeOffset now, CancellationToken ct)
    {
        var tenant = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(t => t.TenantId == tenantId, ct)
            ?? throw new NotFoundException("Tenant was not found.");
        if (tenant.Status != TenantStatus.ACTIVE) throw new ConflictException("Tenant must be ACTIVE for operational access.");
        var terms = await db.TenantSubscriptions.AsNoTracking().Where(s => s.TenantId == tenantId && s.Status == TenantSubscriptionStatus.ACTIVE).ToArrayAsync(ct);
        if (CurrentSubscriptionResolver.Resolve(terms, now) is null)
            throw new ForbiddenException("A current effective ACTIVE subscription is required for operational access.");
    }
}
