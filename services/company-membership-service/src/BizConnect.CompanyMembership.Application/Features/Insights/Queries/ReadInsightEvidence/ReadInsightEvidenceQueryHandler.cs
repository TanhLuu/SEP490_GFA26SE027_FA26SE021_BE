using MediatR;

using BizConnect.CompanyMembership.Application.Features.Insights;
using BizConnect.CompanyMembership.Domain.Entities;
namespace BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadInsightEvidence;
public sealed class ReadInsightEvidenceQueryHandler(IInsightsStore store) : IRequestHandler<ReadInsightEvidenceQuery, InsightEvidencePage>
{
    public async Task<InsightEvidencePage> Handle(ReadInsightEvidenceQuery r, CancellationToken ct)
    {
        if (r.Size is < 1 or > 100 || r.Tenant == Guid.Empty || r.After == Guid.Empty)
            throw new ArgumentException("Invalid evidence page.");
        if (r.Channel == "admin-history")
        {
            var changes = await store.AdminActivityAsync(r.Tenant, r.After, r.Size, ct);
            return InsightsRules.Page(changes.Select(x => (x.AdminActivityId, InsightsRules.Evidence(r.Channel, x.AdminActivityId, x.TenantId, "ADMIN", x.Action, x.ResourceType, x.ResourceId, x.OccurredAt, x.ActorAccountId))).ToArray(), r.Size);
        }
        if (r.Tenant is null || r.Channel != "membership-history")
            throw new ArgumentException("Unsupported evidence channel.");
        var source = await store.HistoryAsync(r.Tenant.Value, r.After, r.Size, ct);
        return InsightsRules.Page(source.Select(h => (h.HistoryId, InsightsRules.Evidence(r.Channel, h.HistoryId, r.Tenant, "BUSINESS", h.EventType, "Membership", h.MembershipId, h.OccurredAt, h.ChangedByAccountId))).ToArray(), r.Size);
    }
}
