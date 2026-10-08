using System.Data;
using BizConnect.PlatformTenant.Application.Features.B2B;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Enums;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;
public sealed class ReferralCapabilityReader(PlatformTenantDbContext db, TimeProvider clock) : IReferralCapabilityReader
{
    public async Task<ReferralCapability> ReadAsync(Guid tenantId, CancellationToken ct)
    {
        // One read snapshot across the existing multi-query resolver. No writes/sequence allocation/domain versions.
        await using var tx = await db.Database.BeginTransactionAsync(db.Database.IsNpgsql() ? IsolationLevel.RepeatableRead : IsolationLevel.Serializable, ct);
        var tenant = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId, ct);
        var now = clock.GetUtcNow();
        var enabled = false;
        if (tenant?.Status == TenantStatus.ACTIVE)
        {
            var terms = await db.TenantSubscriptions.AsNoTracking().Where(x => x.TenantId == tenantId).ToArrayAsync(ct);
            if (CurrentSubscriptionResolver.Resolve(terms, now) is not null)
                enabled = (await new TenantOperationsRepository(db).GetEffectiveFeaturesAsync(tenantId, now, ct))
                    .Features.SingleOrDefault(x => x.Code == "MEMBER_REFERRAL")?.OperationalEnabled == true;
        }
        await tx.CommitAsync(ct);
        return new(tenantId, "MEMBER_REFERRAL", enabled, now);
    }
}
