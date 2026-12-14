using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Commands.CancelSurvey;
public sealed class CancelSurveyCommandHandler(ICommunityAccessAuthorizer authorizer, ISurveyStore repository, IOutboxStore outbox, TimeProvider clock) : IRequestHandler<CancelSurveyCommand, SurveyDto>
{
    public Task<SurveyDto> Handle(CancelSurveyCommand message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        authorizer.EnsureTenantPermission(tenantId, CommunityPermissions.SURVEY_MANAGE);
        return WithSurveyLockAsync(tenantId, id, survey =>
        {
            var now = clock.GetUtcNow();
            // Members only saw the survey once it opened: those are the ones told why it was cancelled.
            var announced = survey.Status == SurveyStatus.OPEN && (survey.OpensAt is null || survey.OpensAt <= now);
            SurveyRules.Cancel(survey, message.Reason);
            if (announced)
                outbox.Append(CommunityLifecycleMessages.SurveyUpdate(survey, $"Khảo sát đã bị hủy. Lý do: {survey.CancellationReason}", now));
            return Task.FromResult(SurveyDto.From(survey, now));
        }, ct);
    }

    private Task<T> WithSurveyLockAsync<T>(Guid tenant, Guid id, Func<BizConnect.CommunityEvent.Domain.Surveys.Survey, Task<T>> work, CancellationToken ct) => repository.WithLockedAsync(tenant, id, survey => work(survey ?? throw new NotFoundException()), ct);
}
