using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Commands.OpenSurvey;
public sealed class OpenSurveyCommandHandler(IOutboxStore outbox, ISurveyStore repository, ICommunityAccessAuthorizer authorizer, TimeProvider clock, IContentMembershipBoundary membership) : IRequestHandler<OpenSurveyCommand, SurveyDto>
{
    public async Task<SurveyDto> Handle(OpenSurveyCommand message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        authorizer.EnsureTenantPermission(tenantId, CommunityPermissions.SURVEY_MANAGE);
        var preview = await repository.FindAsync(tenantId, id, ct) ?? throw new NotFoundException();
        SurveyRules.Open(preview, clock.GetUtcNow());
        await ValidateAudienceAsync(preview, ct);
        var validatedTargets = preview.Audiences.Select(a => (a.AudienceType, a.AudienceId)).ToHashSet();
        return await WithSurveyLockAsync(tenantId, id, survey =>
        {
            SurveyRules.Open(survey, clock.GetUtcNow());
            // A concurrent draft edit must not introduce an unverified audience.
            if (!validatedTargets.SetEquals(survey.Audiences.Select(a => (a.AudienceType, a.AudienceId))))
                throw new ConflictException();
            outbox.Append(SurveyWorkflowRules.OpenedMessage(survey, clock.GetUtcNow()));
            return Task.FromResult(SurveyDto.From(survey, clock.GetUtcNow()));
        }, ct);
    }

    private async Task ValidateAudienceAsync(Survey survey, CancellationToken ct)
    {
        var targets = survey.Audiences.Where(a => a.AudienceType != SurveyAudienceType.ALL_MEMBERS).Select(a => new AudienceTarget(a.AudienceType.ToString(), a.AudienceId!.Value)).ToArray();
        if (!await membership.ValidateAudiencesAsync(survey.TenantId, targets, ct))
            throw new ArgumentException("Audience is not valid for this tenant.");
    }

    private Task<T> WithSurveyLockAsync<T>(Guid tenant, Guid id, Func<BizConnect.CommunityEvent.Domain.Surveys.Survey, Task<T>> work, CancellationToken ct) => repository.WithLockedAsync(tenant, id, survey => work(survey ?? throw new NotFoundException()), ct);
}
