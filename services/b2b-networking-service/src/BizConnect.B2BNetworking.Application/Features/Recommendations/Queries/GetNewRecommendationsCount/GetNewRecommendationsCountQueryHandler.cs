using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Matching;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Recommendations.Queries.GetNewRecommendationsCount;

public sealed class GetNewRecommendationsCountQueryHandler(IMatchingContextStore matching, IRecommendationStore store, MatchingLimits limits, ICurrentActor actor, RecommendationActions recommendations) : IRequestHandler<GetNewRecommendationsCountQuery, NewRecommendationsCountView>
{
    /// <summary>Badge count for the in-app notification: unseen, currently visible partners across the company's needs.</summary>
    public async Task<NewRecommendationsCountView> Handle(GetNewRecommendationsCountQuery q, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, q.CompanyId);
        if (q.TenantId == Guid.Empty) throw new RequestFailure(400, "MATCHING_TENANT_REQUIRED");
        if (!await matching.EligibleAsync(q.TenantId, q.CompanyId, ct)) return new(q.TenantId, 0, 0);
        var needs = await store.OwnScopedNeedsAsync(q.CompanyId, q.TenantId, new Pagination(1, RecommendationActions.MaxCountedNeeds), ct);
        var total = 0; var withNew = 0;
        foreach (var need in needs.Items)
        {
            var count = (await recommendations.NeedViewAsync(need, q.TenantId, limits.MaxTopK, ct)).Items.Count(x => x.IsNew);
            total += count; if (count > 0) withNew++;
        }
        return new(q.TenantId, total, withNew);
    }
}
