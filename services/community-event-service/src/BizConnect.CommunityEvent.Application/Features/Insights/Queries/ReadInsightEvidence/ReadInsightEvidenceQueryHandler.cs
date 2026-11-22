using MediatR;
using BizConnect.CommunityEvent.Application.Features.Insights;
using System.Security.Cryptography;
using System.Text;

namespace BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadInsightEvidence;
public sealed class ReadInsightEvidenceQueryHandler(IInsightsStore store) : IRequestHandler<ReadInsightEvidenceQuery, InsightEvidencePage>
{
    public async Task<InsightEvidencePage> Handle(ReadInsightEvidenceQuery r, CancellationToken ct)
    {
        if (r.Size is < 1 or > 100 || r.Tenant == Guid.Empty || r.After == Guid.Empty)
            throw new ArgumentException("Invalid evidence page.");
        if (r.Tenant is null)
            throw new ArgumentException("Tenant scope required.");
        if (r.Channel == "admin-history")
        {
            var changes = await store.AdminActivityAsync(r.Tenant.Value, r.After, r.Size + 1, ct);
            var items = changes.Take(r.Size).Select(x => new InsightEvidence(new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"community-event-service:{r.Channel}:{x.AdminActivityId:D}:{r.Tenant}")).AsSpan(0, 16)), "community-event-service", $"community-event-service.{r.Channel}.v1", 1, r.Tenant, "ADMIN", x.Action, x.ResourceType, x.ResourceId, "SUCCESS", x.ActorAccountId, null, x.OccurredAt)).ToArray();
            return new(items, changes.Count > r.Size ? changes[r.Size - 1].AdminActivityId : null);
        }
        // Cursor is the ORIGINAL owner UUID, never a timestamp/lookback. A full bounded
        // scan is replayed each operator cycle; late commits are picked up next cycle.
        var rows = r.Channel switch
        {
            "event-created" => await store.EventEvidenceAsync(r.Tenant.Value, r.After, r.Size + 1, ct),
            "attendance" => await store.AttendanceEvidenceAsync(r.Tenant.Value, r.After, r.Size + 1, ct),
            _ => throw new ArgumentException("Unsupported evidence channel.")};
        var values = rows.Take(r.Size).Select(x => new InsightEvidence(new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"community-event-service:{r.Channel}:{x.Source:D}:{r.Tenant}")).AsSpan(0, 16)), "community-event-service", $"community-event-service.{r.Channel}.v1", 1, r.Tenant, "BUSINESS", r.Channel == "event-created" ? "EventCreated" : "AttendanceRecorded", "Event", x.ResourceId, "SUCCESS", x.Actor, null, x.At)).ToArray();
        return new(values, rows.Count > r.Size ? rows[r.Size - 1].Source : null);
    }
}
