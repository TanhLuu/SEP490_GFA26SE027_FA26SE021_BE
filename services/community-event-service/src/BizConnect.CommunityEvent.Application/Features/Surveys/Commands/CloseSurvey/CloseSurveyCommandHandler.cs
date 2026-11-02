using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Commands.CloseSurvey;
public sealed class CloseSurveyCommandHandler(ICommunityAccessAuthorizer authorizer, TimeProvider clock, ISurveyStore repository) : IRequestHandler<CloseSurveyCommand, SurveyDto>
{
    public Task<SurveyDto> Handle(CloseSurveyCommand message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        authorizer.EnsureTenantPermission(tenantId, CommunityPermissions.SURVEY_MANAGE);
        return WithSurveyLockAsync(tenantId, id, survey =>
        {
            SurveyRules.Close(survey, clock.GetUtcNow());
            return Task.FromResult(SurveyDto.From(survey));
        }, ct);
    }

    private Task<T> WithSurveyLockAsync<T>(Guid tenant, Guid id, Func<BizConnect.CommunityEvent.Domain.Surveys.Survey, Task<T>> work, CancellationToken ct) => repository.WithLockedAsync(tenant, id, survey => work(survey ?? throw new NotFoundException()), ct);
}
