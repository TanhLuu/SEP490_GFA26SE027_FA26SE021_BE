using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;

public sealed class AdminActivityLog(PlatformTenantDbContext db, ICurrentAccount account, TimeProvider clock) : IAdminActivityLog
{
    public async Task RecordAsync(string action, string resourceType, Guid? resourceId, Guid? tenantId, CancellationToken ct)
    {
        db.AdminActivities.Add(new AdminActivity
        {
            AdminActivityId = Guid.NewGuid(), TenantId = tenantId, Action = action, ResourceType = resourceType,
            ResourceId = resourceId, ActorAccountId = account.AccountId, OccurredAt = clock.GetUtcNow()
        });
        await db.SaveChangesAsync(ct);
    }
}
