using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Surveys.Queries.GetSurveyResults;

public sealed record GetSurveyResultsQuery(Guid TenantId, Guid Id) : IRequest<SurveyResults>;

public sealed class GetSurveyResultsQueryHandler(
    ISurveyRepository repository, ICommunityAccessAuthorizer authorizer, ISurveyAudienceDirectory directory) : IRequestHandler<GetSurveyResultsQuery, SurveyResults>
{
    public async Task<SurveyResults> Handle(GetSurveyResultsQuery message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        authorizer.EnsureTenantPermission(tenantId, CommunityPermissions.SURVEY_READ);
        var preview = await repository.FindAsync(tenantId, id, ct) ?? throw new NotFoundException();
        IReadOnlyList<Guid>? eligible = null;
        try { eligible = await directory.CompaniesAsync(preview, ct); }
        catch (ExternalDependencyUnavailableException) { /* Historical answers remain readable if Company is unavailable. */ }
        // A consistent aggregate snapshot relative to submissions using the same root lock.
        return await repository.WithReadLockAsync(tenantId, id, survey => repository.ResultsAsync(survey, ct, eligible), ct);
    }
}
