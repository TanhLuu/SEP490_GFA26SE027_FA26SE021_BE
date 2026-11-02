using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurvey;
public sealed class GetSurveyQueryHandler(ISurveyStore repository, ICommunityAccessAuthorizer authorizer, TimeProvider clock) : IRequestHandler<GetSurveyQuery, SurveyDto>
{
    public async Task<SurveyDto> Handle(GetSurveyQuery message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        authorizer.EnsureTenantPermission(tenantId, CommunityPermissions.SURVEY_READ);
        return SurveyDto.From(await repository.FindAsync(tenantId, id, ct) ?? throw new NotFoundException(), clock.GetUtcNow());
    }
}
