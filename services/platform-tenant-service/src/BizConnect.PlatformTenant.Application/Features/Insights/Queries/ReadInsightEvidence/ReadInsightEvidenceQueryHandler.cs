using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.Insights.Queries.ReadInsightEvidence;
public sealed class ReadInsightEvidenceQueryHandler(IInsightsStore store) : IRequestHandler<ReadInsightEvidenceQuery, InsightEvidencePage>
{
    public async Task<InsightEvidencePage> Handle(ReadInsightEvidenceQuery r, CancellationToken ct)
    {
        if (r.Size is < 1 or > 100 || r.Tenant == Guid.Empty || r.After == Guid.Empty)
            throw new ArgumentException("Invalid evidence page.");
        if (r.Channel != "tenant-history")
            throw new ArgumentException("Unsupported evidence channel.");
        var source = await store.HistoryAsync(r.Tenant, r.After, r.Size, ct);
        return InsightsRules.Page(source.Select(h => (h.HistoryId, InsightsRules.Evidence(r.Channel, h.HistoryId, h.TenantId, "ADMIN", "Tenant_" + h.ToStatus, "Tenant", h.TenantId, h.ChangedAt, h.ChangedByAccountId, h.IpAddress))).ToArray(), r.Size);
    }
}
