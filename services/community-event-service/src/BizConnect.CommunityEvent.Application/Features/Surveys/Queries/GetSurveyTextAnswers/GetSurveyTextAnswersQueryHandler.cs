using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyTextAnswers;
public sealed class GetSurveyTextAnswersQueryHandler(ISurveyResultStore results, ICommunityAccessAuthorizer authorizer, ISurveyStore repository) : IRequestHandler<GetSurveyTextAnswersQuery, PageResult<SurveyTextAnswer>>
{
    public Task<PageResult<SurveyTextAnswer>> Handle(GetSurveyTextAnswersQuery request, CancellationToken ct)
    {
        authorizer.EnsureTenantPermission(request.TenantId, CommunityPermissions.SURVEY_READ);
        return WithSurveyReadLockAsync(request.TenantId, request.Id, survey =>
        {
            if (!survey.Questions.Any(q => q.QuestionId == request.QuestionId && q.QuestionType == BizConnect.CommunityEvent.Domain.Enums.SurveyQuestionType.TEXT))
                throw new NotFoundException();
            return results.TextAnswersAsync(survey.SurveyId, request.QuestionId, request.Page, ct);
        }, ct);
    }

    private Task<T> WithSurveyReadLockAsync<T>(Guid tenant, Guid id, Func<BizConnect.CommunityEvent.Domain.Surveys.Survey, Task<T>> work, CancellationToken ct) => repository.WithReadLockAsync(tenant, id, survey => work(survey ?? throw new NotFoundException()), ct);
}
