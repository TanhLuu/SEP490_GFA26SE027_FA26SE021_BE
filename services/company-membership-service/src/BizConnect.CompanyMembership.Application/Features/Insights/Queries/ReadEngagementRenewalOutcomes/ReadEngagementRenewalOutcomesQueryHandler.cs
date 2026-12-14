using MediatR;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadEngagementRenewalOutcomes;

/// <summary>Labels paid terms only after a 30-day renewal window has closed. Missing analysis is never an outcome.</summary>
public sealed class ReadEngagementRenewalOutcomesQueryHandler(IEngagementRenewalReader reader)
    : IRequestHandler<ReadEngagementRenewalOutcomesQuery, EngagementRenewalOutcomePage>
{
    public async Task<EngagementRenewalOutcomePage> Handle(ReadEngagementRenewalOutcomesQuery request, CancellationToken ct)
    {
        var data = await reader.ReadAsync(request.TenantId, request.Since, request.AsOf, request.After, request.Size, ct);
        var items = data.Candidates.Select(candidate =>
        {
            var term = candidate.Term;
            var renewed = data.PaidTerms.Any(next => next.Status == PackageSubscriptionStatus.PAID
                && next.StartsAt < (next.ReplacedAt ?? next.EndsAt)
                && next.MembershipId == term.MembershipId && next.SubscriptionId != term.SubscriptionId
                && next.StartsAt >= term.EndsAt && next.StartsAt <= term.EndsAt!.Value.AddDays(30) && next.EndsAt > term.EndsAt);
            return new EngagementRenewalOutcome(request.TenantId, candidate.CompanyId, term.MembershipId, term.SubscriptionId,
                term.StartsAt!.Value, term.EndsAt!.Value, renewed ? 0 : 1);
        }).ToArray();
        return new(items, data.Next);
    }
}
