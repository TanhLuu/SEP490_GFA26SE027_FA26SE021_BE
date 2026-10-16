using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Surveys.Commands.OpenSurvey;

public sealed record OpenSurveyCommand(Guid TenantId, Guid Id) : IRequest<SurveyDto>;

public sealed class OpenSurveyCommandHandler(
    ISurveyRepository repository, ICommunityAccessAuthorizer authorizer, SurveyAudienceValidation audiences,
    TimeProvider clock) : IRequestHandler<OpenSurveyCommand, SurveyDto>
{
    public async Task<SurveyDto> Handle(OpenSurveyCommand message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        authorizer.EnsureTenantPermission(tenantId, CommunityPermissions.SURVEY_MANAGE);
        var preview = await repository.FindAsync(tenantId, id, ct) ?? throw new NotFoundException();
        preview.Open(clock.GetUtcNow());
        await audiences.ValidateAsync(preview, ct);
        var validatedTargets = preview.Audiences.Select(a => (a.AudienceType, a.AudienceId)).ToHashSet();
        return await repository.WithLockedAsync(tenantId, id, survey =>
        {
            survey.Open(clock.GetUtcNow());
            // A concurrent draft edit must not introduce an unverified audience.
            if (!validatedTargets.SetEquals(survey.Audiences.Select(a => (a.AudienceType, a.AudienceId))))
                throw new ConflictException();
            repository.AnnounceOpened(survey, clock.GetUtcNow());
            return Task.FromResult(SurveyDto.From(survey, clock.GetUtcNow()));
        }, ct);
    }
}
