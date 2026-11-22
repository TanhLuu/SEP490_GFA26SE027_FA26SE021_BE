using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Commands.UpdateSurvey;
public sealed class UpdateSurveyCommandHandler(ISurveyStore repository, ICommunityAccessAuthorizer authorizer, IContentMembershipBoundary membership) : IRequestHandler<UpdateSurveyCommand, SurveyDto>
{
    public async Task<SurveyDto> Handle(UpdateSurveyCommand message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        var request = message.Request;
        authorizer.EnsureTenantPermission(tenantId, CommunityPermissions.SURVEY_MANAGE);
        var preview = await repository.FindAsync(tenantId, id, ct) ?? throw new NotFoundException();
        SurveyRules.Update(preview, request.Title, request.Description, request.AnonymousResponse, request.OpensAt, request.ClosesAt, request.Audiences ?? [], request.Questions ?? []);
        await ValidateAudienceAsync(preview, ct);
        return await WithSurveyLockAsync(tenantId, id, survey =>
        {
            SurveyRules.Update(survey, request.Title, request.Description, request.AnonymousResponse, request.OpensAt, request.ClosesAt, request.Audiences ?? [], request.Questions ?? []);
            return Task.FromResult(SurveyDto.From(survey));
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
