using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Matching.Commands.GenerateNeedRecommendations;

public sealed class GenerateNeedRecommendationsCommandHandler(MatchingContextBuilder builder, MatchingLimits limits, MatchingActions matching)
    : IRequestHandler<GenerateNeedRecommendationsCommand, RecommendationsView>
{
    public async Task<RecommendationsView> Handle(GenerateNeedRecommendationsCommand r, CancellationToken ct)
    {
        var k = limits.TopK(r.TopK);
        var context = await builder.NeedAsync(r.CompanyId, r.BusinessNeedId, r.TenantId, limits.MaxTopK, null, ct);
        var view = await matching.RunAsync(context, ids => builder.NeedAsync(r.CompanyId, r.BusinessNeedId, r.TenantId, limits.MaxTopK, ids, ct),
            interactive: true, ct);
        return view with { Items = view.Items.Take(k).ToArray() };
    }
}
