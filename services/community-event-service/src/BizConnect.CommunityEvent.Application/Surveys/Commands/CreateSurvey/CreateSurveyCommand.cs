using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.Surveys;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Surveys.Commands.CreateSurvey;

public sealed record CreateSurveyCommand(Guid TenantId, SurveyWriteRequest Request) : IRequest<SurveyDto>;

public sealed class CreateSurveyCommandHandler(
    ISurveyRepository repository, ICurrentActor actor, ICommunityAccessAuthorizer authorizer,
    SurveyAudienceValidation audiences, TimeProvider clock) : IRequestHandler<CreateSurveyCommand, SurveyDto>
{
    public async Task<SurveyDto> Handle(CreateSurveyCommand message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var request = message.Request;
        authorizer.EnsureTenantPermission(tenantId, CommunityPermissions.SURVEY_MANAGE);
        var survey = Survey.Create(tenantId, actor.AccountId!.Value, request.Title, request.Description,
            request.AnonymousResponse, request.OpensAt, request.ClosesAt, request.Audiences ?? [], request.Questions ?? [], clock.GetUtcNow());
        await audiences.ValidateAsync(survey, ct);
        await repository.CreateAsync(survey, ct);
        return SurveyDto.From(survey);
    }
}
