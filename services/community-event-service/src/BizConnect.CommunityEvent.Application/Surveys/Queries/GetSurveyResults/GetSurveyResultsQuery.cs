using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Surveys.Queries.GetSurveyResults;

public sealed record GetSurveyResultsQuery(Guid TenantId, Guid Id) : IRequest<SurveyResults>;

public sealed class GetSurveyResultsQueryHandler(
    ISurveyRepository repository, ICommunityAccessAuthorizer authorizer) : IRequestHandler<GetSurveyResultsQuery, SurveyResults>
{
    public Task<SurveyResults> Handle(GetSurveyResultsQuery message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        authorizer.EnsureTenantPermission(tenantId, CommunityPermissions.SURVEY_READ);
        // A consistent aggregate snapshot relative to submissions using the same root lock.
        return repository.WithReadLockAsync(tenantId, id, survey => repository.ResultsAsync(survey, ct), ct);
    }
}
