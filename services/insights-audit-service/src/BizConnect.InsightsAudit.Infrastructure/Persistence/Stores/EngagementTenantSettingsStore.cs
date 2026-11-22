using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Stores;

public sealed class EngagementTenantSettingsStore(InsightsAuditDbContext db) : IEngagementTenantSettingsStore
{
    public Task<EngagementTenantSettings?> FindAsync(Guid tenant, CancellationToken ct) =>
        db.EngagementTenantSettings.SingleOrDefaultAsync(x => x.TenantId == tenant, ct);

    public async Task SaveAsync(EngagementTenantSettings settings, bool isNew, CancellationToken ct)
    {
        if (isNew) db.EngagementTenantSettings.Add(settings);
        // Read tracked with Version as concurrency token: a change saved meanwhile is refused, never overwritten.
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new InsightsFailure(InsightsFailureKind.Conflict, "ENGAGEMENT_SETTINGS_CONFLICT"); }
        catch (DbUpdateException) when (isNew) { throw new InsightsFailure(InsightsFailureKind.Conflict, "ENGAGEMENT_SETTINGS_CONFLICT"); }
    }

    public async Task<IReadOnlyList<Guid>> SharingTenantsAsync(CancellationToken ct) =>
        await db.EngagementTenantSettings.AsNoTracking().Where(x => x.ShareForTraining).Select(x => x.TenantId).ToArrayAsync(ct);
}
