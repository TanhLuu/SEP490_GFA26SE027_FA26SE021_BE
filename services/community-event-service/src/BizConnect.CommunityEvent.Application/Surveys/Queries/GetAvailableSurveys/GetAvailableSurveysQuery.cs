using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Surveys.Queries.GetAvailableSurveys;

public sealed record GetAvailableSurveysQuery(Guid TenantId, PageRequest Page) : IRequest<PageResult<SurveySummary>>;

public sealed class GetAvailableSurveysQueryHandler(
    ISurveyRepository repository, SurveyAccess participantAccess, TimeProvider clock) : IRequestHandler<GetAvailableSurveysQuery, PageResult<SurveySummary>>
{
    public async Task<PageResult<SurveySummary>> Handle(GetAvailableSurveysQuery message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var page = message.Page;
        var reader = await participantAccess.ResolveAsync(tenantId, ct);
        return await repository.ListAsync(tenantId, page, "OPEN", reader, clock.GetUtcNow(), ct);
    }
}
