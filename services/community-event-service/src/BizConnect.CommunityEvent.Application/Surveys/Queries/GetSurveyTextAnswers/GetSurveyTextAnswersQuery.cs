using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Surveys.Queries.GetSurveyTextAnswers;

public sealed record GetSurveyTextAnswersQuery(Guid TenantId, Guid Id, Guid QuestionId, PageRequest Page)
    : IRequest<PageResult<SurveyTextAnswer>>;
public sealed class GetSurveyTextAnswersQueryHandler(ISurveyRepository repository, ICommunityAccessAuthorizer authorizer)
    : IRequestHandler<GetSurveyTextAnswersQuery, PageResult<SurveyTextAnswer>>
{
    public Task<PageResult<SurveyTextAnswer>> Handle(GetSurveyTextAnswersQuery request, CancellationToken ct)
    {
        authorizer.EnsureTenantPermission(request.TenantId, CommunityPermissions.SURVEY_READ);
        return repository.WithReadLockAsync(request.TenantId, request.Id,
            survey => repository.TextAnswersAsync(survey, request.QuestionId, request.Page, ct), ct);
    }
}
