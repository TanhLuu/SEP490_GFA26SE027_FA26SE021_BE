using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Recommendations;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Matching.Commands.ExplainRecommendation;

public sealed class ExplainRecommendationCommandHandler(MatchingContextBuilder builder, RecommendationActions recommendations,
    IB2BMatchingAiClient ai, MatchingLimits limits) : IRequestHandler<ExplainRecommendationCommand, RecommendationExplanationView>
{
    public async Task<RecommendationExplanationView> Handle(ExplainRecommendationCommand request, CancellationToken ct)
    {
        if (request.ClientRequestId == Guid.Empty || request.RecommendedCompanyId == Guid.Empty)
            throw new RequestFailure(400, "AI_EXPLANATION_INVALID_REQUEST");
        var need = await builder.ReadableNeedAsync(request.OwnerCompanyId, request.SubjectId, request.TenantId, ct);
        var stored = await recommendations.NeedViewAsync(need, request.TenantId, limits.TopK(limits.MaxTopK), ct);
        var recommendation = stored.Items.SingleOrDefault(x => x.CompanyId == request.RecommendedCompanyId);
        if (recommendation is null)
            throw new RequestFailure(404, "RECOMMENDATION_NOT_FOUND");
        if (recommendation.ScoreKind == BasicMatching.ScoreKind)
            throw new RequestFailure(503, "AI_EXPLANATION_UNAVAILABLE");
        var related = recommendation.RelatedPost ?? throw new RequestFailure(409, "RECOMMENDATION_CHANGED");
        var context = await builder.NeedAsync(request.OwnerCompanyId, request.SubjectId, request.TenantId, limits.MaxTopK, null, ct);
        return await ai.ExplainAsync(context, request.RecommendedCompanyId, related.BusinessNeedId, related.SourceVersion, request.ClientRequestId, ct);
    }
}
