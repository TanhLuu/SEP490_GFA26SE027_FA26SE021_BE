using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.RestoreNeedRecommendation;

public sealed class RestoreNeedRecommendationCommandHandler(RecommendationActions reader) : IRequestHandler<RestoreNeedRecommendationCommand, Unit>
{
    public Task<Unit> Handle(RestoreNeedRecommendationCommand r, CancellationToken ct) =>
        reader.SetDismissedAsync(r.CompanyId, r.BusinessNeedId, r.RecommendedCompanyId, false, ct);
}
