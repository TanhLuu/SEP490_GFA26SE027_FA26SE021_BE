using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Stores;

public sealed class EngagementScheduleStore(InsightsAuditDbContext db) : IEngagementScheduleStore
{
    public async Task<EngagementScheduleSettings> GetAsync(CancellationToken ct) =>
        await db.EngagementSchedules.SingleOrDefaultAsync(x => x.SettingsId == EngagementScheduleSettings.SingletonId, ct)
        ?? throw new InsightsFailure(InsightsFailureKind.Unavailable, "SCHEDULE_NOT_CONFIGURED");

    public async Task SaveAsync(EngagementScheduleSettings settings, CancellationToken ct)
    {
        // The row was read tracked and Version is a concurrency token: a change saved meanwhile by someone else is refused.
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new InsightsFailure(InsightsFailureKind.Conflict, "SCHEDULE_VERSION_CONFLICT"); }
    }

    public Task MarkRunAsync(DateTimeOffset at, CancellationToken ct) =>
        db.EngagementSchedules.Where(x => x.SettingsId == EngagementScheduleSettings.SingletonId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.LastRunAt, at), ct);
}
