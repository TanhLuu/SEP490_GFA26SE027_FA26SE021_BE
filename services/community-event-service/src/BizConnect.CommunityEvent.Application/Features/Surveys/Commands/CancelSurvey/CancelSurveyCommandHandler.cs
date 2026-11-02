using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Commands.CancelSurvey;
public sealed class CancelSurveyCommandHandler(ICommunityAccessAuthorizer authorizer, ISurveyStore repository) : IRequestHandler<CancelSurveyCommand, SurveyDto>
{
    public Task<SurveyDto> Handle(CancelSurveyCommand message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        authorizer.EnsureTenantPermission(tenantId, CommunityPermissions.SURVEY_MANAGE);
        return WithSurveyLockAsync(tenantId, id, survey =>
        {
            SurveyRules.Cancel(survey);
            return Task.FromResult(SurveyDto.From(survey));
        }, ct);
    }

    private Task<T> WithSurveyLockAsync<T>(Guid tenant, Guid id, Func<BizConnect.CommunityEvent.Domain.Surveys.Survey, Task<T>> work, CancellationToken ct) => repository.WithLockedAsync(tenant, id, survey => work(survey ?? throw new NotFoundException()), ct);
}
