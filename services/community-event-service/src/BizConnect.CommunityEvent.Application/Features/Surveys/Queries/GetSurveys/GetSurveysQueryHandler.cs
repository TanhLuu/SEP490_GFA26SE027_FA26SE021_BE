using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveys;
public sealed class GetSurveysQueryHandler(ISurveyStore repository, ICommunityAccessAuthorizer authorizer, TimeProvider clock) : IRequestHandler<GetSurveysQuery, PageResult<SurveySummary>>
{
    public Task<PageResult<SurveySummary>> Handle(GetSurveysQuery message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var page = message.Page;
        var status = message.Status;
        authorizer.EnsureTenantPermission(tenantId, CommunityPermissions.SURVEY_READ);
        if (status is not null && status != "SCHEDULED" && !EnumText.IsDefined<SurveyStatus>(status))
            throw new ArgumentException("Invalid status.");
        return repository.ListAsync(tenantId, page, status, null, clock.GetUtcNow(), ct);
    }
}
