using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.ResolveSurveyReader;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetAvailableSurveys;
public sealed class GetAvailableSurveysQueryHandler(ISender sender, ISurveyStore repository, TimeProvider clock) : IRequestHandler<GetAvailableSurveysQuery, PageResult<SurveySummary>>
{
    public async Task<PageResult<SurveySummary>> Handle(GetAvailableSurveysQuery message, CancellationToken ct)
    {
        if (message.View is not (null or "pending" or "submitted"))
            throw new ArgumentException("Invalid survey view.");
        var tenantId = message.TenantId;
        var page = message.Page;
        var reader = await sender.Send(new ResolveSurveyReaderQuery(tenantId), ct);
        return await repository.ListAsync(tenantId, page, message.View == "submitted" ? null : nameof(BizConnect.CommunityEvent.Domain.Enums.SurveyStatus.OPEN), reader, clock.GetUtcNow(), ct, message.View);
    }
}
