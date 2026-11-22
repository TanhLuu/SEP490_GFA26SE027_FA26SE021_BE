using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.InsightsAudit.Infrastructure.External;

/// <summary>
/// Resolves audit actors through IAM with the association's own InsightsRead token, after narrowing the ids to accounts
/// that really appear in that association's audit log, so the endpoint cannot be used to look up arbitrary accounts.
/// </summary>
public sealed class AuditActorNameClient(InsightsAuditDbContext db, OwnerProjectionSync owners) : IAuditActorNames
{
    public async Task<IReadOnlyList<AuditActorLabel>> ReadAsync(Guid tenant, IReadOnlyCollection<Guid> accounts, CancellationToken ct)
    {
        var recorded = await db.AuditEvents.AsNoTracking()
            .Where(x => x.TenantId == tenant && x.ActorType == AuditActorType.ACCOUNT && x.ActorId != null && accounts.Contains(x.ActorId.Value))
            .Select(x => x.ActorId!.Value).Distinct().ToArrayAsync(ct);
        if (recorded.Length == 0) return [];
        var query = string.Join("&", recorded.Order().Select(id => "ids=" + id.ToString("D")));
        var labels = await owners.GetAsync<AuditActorLabel[]>("iam-service", tenant,
            $"api/internal/insights/audit-actors?tenantId={tenant:D}&{query}", Guid.NewGuid(), ct);
        return labels.Where(x => recorded.Contains(x.AccountId) && x.Kind is "PLATFORM" or "ACCOUNT")
            .Select(x => x.Kind == "PLATFORM" ? x with { DisplayName = null } : x).ToArray();
    }
}
