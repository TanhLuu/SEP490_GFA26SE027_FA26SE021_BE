using BizConnect.B2BNetworking.Application.Features.Matching;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Recommendations.Queries.GetNeedRecommendations;

public sealed class GetNeedRecommendationsQueryHandler(MatchingContextBuilder builder, MatchingLimits limits, RecommendationActions recommendations) : IRequestHandler<GetNeedRecommendationsQuery, StoredRecommendationsView>
{
    public async Task<StoredRecommendationsView> Handle(GetNeedRecommendationsQuery q, CancellationToken ct)
    {
        var k = limits.TopK(q.TopK);
        var need = await builder.ReadableNeedAsync(q.CompanyId, q.BusinessNeedId, q.TenantId, ct);
        return await recommendations.NeedViewAsync(need, q.TenantId, k, ct);
    }
}
