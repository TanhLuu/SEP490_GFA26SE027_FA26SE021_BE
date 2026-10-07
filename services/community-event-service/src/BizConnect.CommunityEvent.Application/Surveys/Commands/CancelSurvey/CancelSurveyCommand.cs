using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Surveys.Commands.CancelSurvey;

public sealed record CancelSurveyCommand(Guid TenantId, Guid Id) : IRequest<SurveyDto>;

public sealed class CancelSurveyCommandHandler(
    ISurveyRepository repository, ICommunityAccessAuthorizer authorizer) : IRequestHandler<CancelSurveyCommand, SurveyDto>
{
    public Task<SurveyDto> Handle(CancelSurveyCommand message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        authorizer.EnsureTenantPermission(tenantId, CommunityPermissions.SURVEY_MANAGE);
        return repository.WithLockedAsync(tenantId, id, survey =>
        {
            survey.Cancel();
            return Task.FromResult(SurveyDto.From(survey));
        }, ct);
    }
}
