using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Domain.Entities;

namespace BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;

public sealed class AdminActivityLog(B2BNetworkingDbContext db, ICurrentActor actor, IClock clock) : IAdminActivityLog
{
    public async Task RecordAsync(string action, string resourceType, Guid? resourceId, Guid? tenantId, CancellationToken ct)
    {
        db.Set<AdminActivity>().Add(new AdminActivity
        {
            AdminActivityId = Guid.NewGuid(), TenantId = tenantId, Action = action, ResourceType = resourceType,
            ResourceId = resourceId, ActorAccountId = actor.AccountId, OccurredAt = clock.UtcNow
        });
        await db.SaveChangesAsync(ct);
    }
}
