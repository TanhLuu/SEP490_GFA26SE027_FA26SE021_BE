using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.DismissNeedRecommendation;

public sealed class DismissNeedRecommendationCommandHandler(RecommendationActions reader) : IRequestHandler<DismissNeedRecommendationCommand, Unit>
{
    public Task<Unit> Handle(DismissNeedRecommendationCommand r, CancellationToken ct) =>
        reader.SetDismissedAsync(r.CompanyId, r.BusinessNeedId, r.RecommendedCompanyId, true, ct);
}
