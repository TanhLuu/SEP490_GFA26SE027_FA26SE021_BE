using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyResponses;
public sealed class GetSurveyResponsesQueryHandler(ISurveyResultStore results, ISurveyStore repository,
    ICommunityAccessAuthorizer authorizer, IParticipantDirectory names)
    : IRequestHandler<GetSurveyResponsesQuery, PageResult<SurveyResponseDetail>>
{
    public async Task<PageResult<SurveyResponseDetail>> Handle(GetSurveyResponsesQuery request, CancellationToken ct)
    {
        authorizer.EnsureTenantPermission(request.TenantId, CommunityPermissions.SURVEY_READ);
        var page = await repository.WithReadLockAsync(request.TenantId, request.Id, survey =>
        {
            if (survey is null) throw new NotFoundException();
            // Never expose identity, response links or precise submission times
            // of an anonymous survey, even if legacy rows have identity values.
            if (survey.AnonymousResponse) throw new ForbiddenException(SurveyCodes.AnonymousResponses);
            return results.ResponsesAsync(request.TenantId, survey.SurveyId, request.Page, ct);
        }, ct);
        IReadOnlyList<ParticipantName> directory = [];
        var companies = page.Items.Where(r => r.CompanyId.HasValue).Select(r => r.CompanyId!.Value).Distinct().ToArray();
        if (companies.Length > 0)
        {
            try { directory = await names.ReadAsync(request.TenantId, [], companies, ct); }
            catch (ExternalDependencyUnavailableException) { /* Historical responses remain readable without current directory names. */ }
        }
        return page with { Items = page.Items.Select(r => r with
        {
            CompanyName = directory.FirstOrDefault(n => n.CompanyId == r.CompanyId)?.CompanyName,
            AccountName = directory.FirstOrDefault(n => n.CompanyId == r.CompanyId && n.AccountId == r.AccountId)?.AccountName
        }).ToArray() };
    }
}
