using System.Globalization;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Infrastructure.External;

/// <summary>Company owns paid terms and renewal outcomes; Insights never joins its database.</summary>
public sealed class CompanyEngagementRenewalOutcomes(OwnerProjectionSync owners) : IEngagementRenewalOutcomes
{
    private sealed record Page(IReadOnlyList<EngagementRenewalOutcome> Items, Guid? Next);
    public async Task<IReadOnlyList<EngagementRenewalOutcome>> ReadAsync(Guid tenant, DateTimeOffset since, DateTimeOffset asOf, CancellationToken ct)
    {
        var rows = new List<EngagementRenewalOutcome>();
        var cursors = new HashSet<Guid>();
        Guid? after = null;
        do
        {
            var path = $"api/internal/insights/engagement-renewal-outcomes?tenantId={tenant:D}&size=200"
                + $"&since={Uri.EscapeDataString(since.ToString("O", CultureInfo.InvariantCulture))}&asOf={Uri.EscapeDataString(asOf.ToString("O", CultureInfo.InvariantCulture))}"
                + (after is { } cursor ? $"&after={cursor:D}" : "");
            var page = await owners.GetAsync<Page>("company-membership-service", tenant, path, Guid.NewGuid(), ct);
            ReportingRules.Require(page.Items.Count <= 200 && page.Items.All(x => x.TenantId == tenant && x.CompanyId != Guid.Empty
                && x.MembershipId != Guid.Empty && x.SubscriptionId != Guid.Empty && x.NonRenewal is 0 or 1
                && x.StartsAt < x.EndsAt && x.EndsAt >= since && x.EndsAt <= asOf.AddDays(-30))
                && (page.Next is null || page.Next != Guid.Empty && cursors.Add(page.Next.Value)), "SOURCE_CONTRACT_INVALID", InsightsFailureKind.Unavailable);
            rows.AddRange(page.Items);
            ReportingRules.Require(rows.Count <= 30000, "SOURCE_CONTRACT_INVALID", InsightsFailureKind.Unavailable);
            after = page.Next;
        } while (after is not null);
        ReportingRules.Require(rows.Select(x => x.SubscriptionId).Distinct().Count() == rows.Count, "SOURCE_CONTRACT_INVALID", InsightsFailureKind.Unavailable);
        return rows;
    }
}
