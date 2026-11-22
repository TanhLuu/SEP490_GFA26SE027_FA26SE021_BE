using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Matching;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Recommendations.Queries.GetNeedRecommendationsOverview;

public sealed class GetNeedRecommendationsOverviewQueryHandler(IMatchingContextStore matching, IRecommendationStore store, MatchingLimits limits, ICurrentActor actor, RecommendationActions recommendations) : IRequestHandler<GetNeedRecommendationsOverviewQuery, PagedResult<NeedRecommendationsSummary>>
{
    public async Task<PagedResult<NeedRecommendationsSummary>> Handle(GetNeedRecommendationsOverviewQuery q, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, q.CompanyId);
        if (q.TenantId == Guid.Empty) throw new RequestFailure(400, "MATCHING_TENANT_REQUIRED");
        if (q.PerNeed < 1 || q.PerNeed > limits.MaxTopK) throw new RequestFailure(400, "INVALID_MATCHING_TOP_K");
        var pagination = new Pagination(q.Page, q.PageSize); _ = pagination.Offset;
        if (!await matching.EligibleAsync(q.TenantId, q.CompanyId, ct))
            throw new RequestFailure(403, "MATCHING_NEED_TENANT_SCOPE_REQUIRED");
        var needs = await store.OwnScopedNeedsAsync(q.CompanyId, q.TenantId, pagination, ct);
        var items = new List<NeedRecommendationsSummary>();
        foreach (var need in needs.Items)
        {
            // NewCount covers the whole stored list, not only the top PerNeed shown in the overview.
            var full = await recommendations.NeedViewAsync(need, q.TenantId, limits.MaxTopK, ct);
            items.Add(new(need.BusinessNeedId, need.Title, need.NeedType.ToString(), full.Items.Count(x => x.IsNew),
                full with { Items = full.Items.Take(q.PerNeed).ToArray() }));
        }
        return new(items, needs.Page, needs.PageSize, needs.TotalCount);
    }
}
