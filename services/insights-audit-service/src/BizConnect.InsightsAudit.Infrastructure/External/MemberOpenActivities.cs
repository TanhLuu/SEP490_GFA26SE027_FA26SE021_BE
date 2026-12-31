using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Infrastructure.External;

/// <summary>Asks Community-Event for what the member can still join. A suggestion is only less specific without it.</summary>
public sealed class MemberOpenActivities(OwnerProjectionSync owners, TimeProvider clock) : IMemberOpenActivities
{
    private sealed record Source(Guid TenantId, Guid CompanyId, OpenActivity[] Items);

    public async Task<IReadOnlyList<OpenActivity>> ReadAsync(Guid tenant, Guid company, Guid membership, Guid correlation, CancellationToken ct)
    {
        try
        {
            var source = await owners.GetAsync<Source>("community-event-service", tenant,
                $"api/internal/insights/open-activities/{company:D}?tenantId={tenant:D}&membershipId={membership:D}", correlation, ct);
            if (source.TenantId != tenant || source.CompanyId != company || source.Items is null) return [];
            var now = clock.GetUtcNow();
            return source.Items.Where(x => x is { Kind: "EVENT" or "SURVEY" or "VOTE" } && !string.IsNullOrWhiteSpace(x.Title) && (x.At is null || x.At > now)).Take(20).ToArray();
        }
        catch (InsightsFailure) { return []; }
    }
}
