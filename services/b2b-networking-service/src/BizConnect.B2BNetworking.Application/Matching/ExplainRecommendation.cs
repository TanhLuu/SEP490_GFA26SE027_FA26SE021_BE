using BizConnect.B2BNetworking.Application.Recommendations;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Matching;

public sealed record ExplainRecommendationCommand(Guid TenantId, Guid OwnerCompanyId, Guid SubjectId,
    Guid RecommendedCompanyId, Guid ClientRequestId) : IRequest<RecommendationExplanationView>;
public sealed class ExplainRecommendationHandler(MatchingContextBuilder builder, RecommendationReader reader,
    IB2BMatchingAiClient ai, MatchingLimits limits) : IRequestHandler<ExplainRecommendationCommand, RecommendationExplanationView>
{
    public async Task<RecommendationExplanationView> Handle(ExplainRecommendationCommand request, CancellationToken ct)
    {
        if (request.ClientRequestId == Guid.Empty || request.RecommendedCompanyId == Guid.Empty)
            throw new RequestFailure(400, "AI_EXPLANATION_INVALID_REQUEST");
        var stored = await reader.NeedAsync(new(request.OwnerCompanyId, request.SubjectId, request.TenantId, limits.MaxTopK), ct);
        if (!stored.Items.Any(x => x.CompanyId == request.RecommendedCompanyId))
            throw new RequestFailure(404, "RECOMMENDATION_NOT_FOUND");
        var context = await builder.NeedAsync(request.OwnerCompanyId, request.SubjectId, request.TenantId, limits.MaxTopK, null, ct);
        return await ai.ExplainAsync(context, request.RecommendedCompanyId, request.ClientRequestId, ct);
    }
}
