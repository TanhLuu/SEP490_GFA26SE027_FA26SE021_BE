using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Surveys.Queries.GetSurvey;

public sealed record GetSurveyQuery(Guid TenantId, Guid Id) : IRequest<SurveyDto>;

public sealed class GetSurveyQueryHandler(
    ISurveyRepository repository, ICommunityAccessAuthorizer authorizer, TimeProvider clock) : IRequestHandler<GetSurveyQuery, SurveyDto>
{
    public async Task<SurveyDto> Handle(GetSurveyQuery message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        authorizer.EnsureTenantPermission(tenantId, CommunityPermissions.SURVEY_READ);
        return SurveyDto.From(await repository.FindAsync(tenantId, id, ct) ?? throw new NotFoundException(), clock.GetUtcNow());
    }
}
