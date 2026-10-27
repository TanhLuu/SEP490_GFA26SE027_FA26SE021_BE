using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Surveys.Queries.GetSurveys;

public sealed record GetSurveysQuery(Guid TenantId, PageRequest Page, string? Status) : IRequest<PageResult<SurveySummary>>;

public sealed class GetSurveysQueryHandler(
    ISurveyRepository repository, ICommunityAccessAuthorizer authorizer, TimeProvider clock) : IRequestHandler<GetSurveysQuery, PageResult<SurveySummary>>
{
    public Task<PageResult<SurveySummary>> Handle(GetSurveysQuery message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var page = message.Page;
        var status = message.Status;
        authorizer.EnsureTenantPermission(tenantId, CommunityPermissions.SURVEY_READ);
        if (status is not null && status != "SCHEDULED" && !EnumText.IsDefined<SurveyStatus>(status)) throw new ArgumentException("Invalid status.");
        return repository.ListAsync(tenantId, page, status, null, clock.GetUtcNow(), ct);
    }
}
