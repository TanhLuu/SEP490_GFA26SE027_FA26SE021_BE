using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Surveys.Commands.CloseSurvey;

public sealed record CloseSurveyCommand(Guid TenantId, Guid Id) : IRequest<SurveyDto>;

public sealed class CloseSurveyCommandHandler(
    ISurveyRepository repository, ICommunityAccessAuthorizer authorizer, TimeProvider clock) : IRequestHandler<CloseSurveyCommand, SurveyDto>
{
    public Task<SurveyDto> Handle(CloseSurveyCommand message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        authorizer.EnsureTenantPermission(tenantId, CommunityPermissions.SURVEY_MANAGE);
        return repository.WithLockedAsync(tenantId, id, survey =>
        {
            survey.Close(clock.GetUtcNow());
            return Task.FromResult(SurveyDto.From(survey));
        }, ct);
    }
}
