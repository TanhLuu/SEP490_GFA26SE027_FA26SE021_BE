using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Surveys;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Commands.CreateSurvey;
public sealed class CreateSurveyCommandHandler(ISurveyStore repository, ICurrentActor actor, ICommunityAccessAuthorizer authorizer, TimeProvider clock, IContentMembershipBoundary membership) : IRequestHandler<CreateSurveyCommand, SurveyDto>
{
    public async Task<SurveyDto> Handle(CreateSurveyCommand message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var request = message.Request;
        authorizer.EnsureTenantPermission(tenantId, CommunityPermissions.SURVEY_MANAGE);
        var survey = SurveyRules.Create(tenantId, actor.AccountId!.Value, request.Title, request.Description, request.AnonymousResponse, request.OpensAt, request.ClosesAt, request.Audiences ?? [], request.Questions ?? [], clock.GetUtcNow());
        await ValidateAudienceAsync(survey, ct);
        await repository.CreateAsync(survey, ct);
        return SurveyDto.From(survey);
    }

    private async Task ValidateAudienceAsync(Survey survey, CancellationToken ct)
    {
        var targets = survey.Audiences.Where(a => a.AudienceType != SurveyAudienceType.ALL_MEMBERS).Select(a => new AudienceTarget(a.AudienceType.ToString(), a.AudienceId!.Value)).ToArray();
        if (!await membership.ValidateAudiencesAsync(survey.TenantId, targets, ct))
            throw new ArgumentException("Audience is not valid for this tenant.");
    }
}
