using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Integration;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
public sealed class AdminActivityLog(CommunityEventDbContext db, ICurrentActor actor, TimeProvider clock) : IAdminActivityLog
{
    public async Task RecordAsync(string action, string resourceType, Guid? resourceId, Guid? tenantId, CancellationToken ct)
    {
        db.AdminActivities.Add(new AdminActivity
        {
            AdminActivityId = Guid.NewGuid(), TenantId = tenantId, Action = action, ResourceType = resourceType,
            ResourceId = resourceId, ActorAccountId = actor.AccountId, OccurredAt = clock.GetUtcNow()
        });
        await db.SaveChangesAsync(ct);
    }
}
