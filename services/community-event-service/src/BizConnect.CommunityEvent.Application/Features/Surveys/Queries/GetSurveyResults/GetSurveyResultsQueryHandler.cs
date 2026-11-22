using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyResults;
public sealed class GetSurveyResultsQueryHandler(ISurveyResultStore results, ISurveyStore repository, ICommunityAccessAuthorizer authorizer, ISurveyAudienceDirectory directory) : IRequestHandler<GetSurveyResultsQuery, SurveyResults>
{
    public async Task<SurveyResults> Handle(GetSurveyResultsQuery message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        authorizer.EnsureTenantPermission(tenantId, CommunityPermissions.SURVEY_READ);
        var preview = await repository.FindAsync(tenantId, id, ct) ?? throw new NotFoundException();
        IReadOnlyList<Guid>? eligible = null;
        try
        {
            eligible = await directory.CompaniesAsync(preview, ct);
        }
        catch (ExternalDependencyUnavailableException)
        { /* Historical answers remain readable if Company is unavailable. */
        }

        // A consistent aggregate snapshot relative to submissions using the same root lock.
        return await WithSurveyReadLockAsync(tenantId, id, survey => ResultsAsync(survey, eligible, ct), ct);
    }

    private async Task<SurveyResults> ResultsAsync(BizConnect.CommunityEvent.Domain.Surveys.Survey survey, IReadOnlyList<Guid>? eligible, CancellationToken ct)
    {
        var data = await results.ReadResultsAsync(survey.SurveyId, eligible, ct);
        // Only bounded questionnaire and SQL aggregates are materialized. No raw response identities/text.
        var questions = survey.Questions.OrderBy(q => q.SortOrder).ThenBy(q => q.QuestionId).Select(q =>
        {
            data.Answers.TryGetValue(q.QuestionId, out var stat);
            var options = q.Options.OrderBy(o => o.SortOrder).ThenBy(o => o.OptionId).Select(o =>
            {
                var count = data.Choices.GetValueOrDefault(o.OptionId);
                return new SurveyOptionResult(o.OptionId, o.OptionText, count, stat?.Answered > 0 ? 100m * count / stat.Answered : null);
            }).ToArray();
            return new SurveyQuestionResult(q.QuestionId, q.QuestionText, q.QuestionType, stat?.Answered ?? 0, stat?.Numeric ?? 0, stat?.Average, options);
        }).ToArray();
        var eligibleIds = eligible?.Distinct().ToArray();
        // Legacy anonymous responses have no recoverable company identity; unknown is not zero.
        var complete = !survey.AnonymousResponse || data.Participating == data.Total;
        return new(survey.SurveyId, data.Total, questions, complete ? data.Participating : null, eligibleIds?.LongLength, complete ? data.EligibleParticipating : null, complete && eligibleIds is { Length: > 0 } ? 100m * data.EligibleParticipating / eligibleIds.LongLength : null);
    }

    private Task<T> WithSurveyReadLockAsync<T>(Guid tenant, Guid id, Func<BizConnect.CommunityEvent.Domain.Surveys.Survey, Task<T>> work, CancellationToken ct) => repository.WithReadLockAsync(tenant, id, survey => work(survey ?? throw new NotFoundException()), ct);
}
