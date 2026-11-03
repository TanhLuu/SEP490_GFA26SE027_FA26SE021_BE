using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Matching;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.MarkNeedRecommendationsSeen;

public sealed class MarkNeedRecommendationsSeenCommandHandler(MatchingContextBuilder builder, IRecommendationStore store, MatchingLimits limits, ICurrentActor actor, IClock clock, RecommendationActions recommendations) : IRequestHandler<MarkNeedRecommendationsSeenCommand, Unit>
{
    public async Task<Unit> Handle(MarkNeedRecommendationsSeenCommand q, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, q.CompanyId);
        if (q.CompanyIds is null || q.CompanyIds.Count < 1 || q.CompanyIds.Count > limits.MaxTopK ||
            q.CompanyIds.Any(x => x == Guid.Empty) || q.CompanyIds.Distinct().Count() != q.CompanyIds.Count)
            throw new RequestFailure(400, "INVALID_SEEN_RECOMMENDATIONS");
        var need = await builder.ReadableNeedAsync(q.CompanyId, q.BusinessNeedId, q.TenantId, ct);
        var visible = await recommendations.NeedViewAsync(need, q.TenantId, limits.MaxTopK, ct);
        // Ignore partners no longer visible since the client's read. Never clear
        // unseen lower-ranked partners or another tenant's unseen list wholesale.
        var ids = visible.Items.Where(x => q.CompanyIds.Contains(x.CompanyId)).Select(x => x.CompanyId).ToArray();
        await store.MarkSeenAsync(need.BusinessNeedId, ids, clock.UtcNow, ct);
        return Unit.Value;
    }
}
