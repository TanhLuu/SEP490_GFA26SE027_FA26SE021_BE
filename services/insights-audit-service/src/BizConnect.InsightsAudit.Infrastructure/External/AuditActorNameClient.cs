using BizConnect.InsightsAudit.Application.Features.Audit;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.InsightsAudit.Infrastructure.External;

/// <summary>
/// Resolves audit actors through IAM with the InsightsRead token of the scope being read, after narrowing the ids to accounts
/// that really appear in that scope's audit log, so the endpoint cannot be used to look up arbitrary accounts.
/// </summary>
public sealed class AuditActorNameClient(InsightsAuditDbContext db, OwnerProjectionSync owners) : IAuditActorNames
{
    public async Task<IReadOnlyList<AuditActorLabel>> ReadAsync(Guid? tenant, IReadOnlyCollection<Guid> accounts, CancellationToken ct)
    {
        var recorded = await db.AuditEvents.AsNoTracking()
            .Where(x => (tenant == null || x.TenantId == tenant) && x.ActorType == AuditActorType.ACCOUNT && x.ActorId != null && accounts.Contains(x.ActorId.Value))
            .Select(x => x.ActorId!.Value).Distinct().ToArrayAsync(ct);
        if (recorded.Length == 0) return [];
        var query = string.Join("&", recorded.Order().Select(id => "ids=" + id.ToString("D")));
        var labels = await owners.GetAsync<AuditActorLabel[]>("iam-service", tenant,
            "api/internal/insights/audit-actors?" + (tenant is { } id ? $"tenantId={id:D}&" : "") + query, Guid.NewGuid(), ct);
        return labels.Where(x => recorded.Contains(x.AccountId) && x.Kind is "PLATFORM" or "ACCOUNT")
            .Select(x => x.Kind == "PLATFORM" && tenant is not null ? x with { DisplayName = null } : x).ToArray();
    }

    public async Task<IReadOnlyDictionary<Guid, string>> AssociationsAsync(IReadOnlyCollection<Guid> tenants, CancellationToken ct)
    {
        if (tenants.Count == 0) return new Dictionary<Guid, string>();
        var query = string.Join("&", tenants.Order().Select(id => "ids=" + id.ToString("D")));
        var rows = await owners.GetAsync<AssociationName[]>("platform-tenant-service", null, "api/internal/insights/association-names?" + query, Guid.NewGuid(), ct);
        return rows.ToDictionary(x => x.TenantId, x => x.DisplayName);
    }

    private sealed record AssociationName(Guid TenantId, string DisplayName);
}
