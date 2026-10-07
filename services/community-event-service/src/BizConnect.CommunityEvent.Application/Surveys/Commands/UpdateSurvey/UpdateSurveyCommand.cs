using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Surveys.Commands.UpdateSurvey;

public sealed record UpdateSurveyCommand(Guid TenantId, Guid Id, SurveyWriteRequest Request) : IRequest<SurveyDto>;

public sealed class UpdateSurveyCommandHandler(
    ISurveyRepository repository, ICommunityAccessAuthorizer authorizer, SurveyAudienceValidation audiences) : IRequestHandler<UpdateSurveyCommand, SurveyDto>
{
    public async Task<SurveyDto> Handle(UpdateSurveyCommand message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        var request = message.Request;
        authorizer.EnsureTenantPermission(tenantId, CommunityPermissions.SURVEY_MANAGE);
        var preview = await repository.FindAsync(tenantId, id, ct) ?? throw new NotFoundException();
        preview.Update(request.Title, request.Description, request.AnonymousResponse, request.OpensAt, request.ClosesAt,
            request.Audiences ?? [], request.Questions ?? []);
        await audiences.ValidateAsync(preview, ct);
        return await repository.WithLockedAsync(tenantId, id, survey =>
        {
            survey.Update(request.Title, request.Description, request.AnonymousResponse, request.OpensAt, request.ClosesAt,
                request.Audiences ?? [], request.Questions ?? []);
            return Task.FromResult(SurveyDto.From(survey));
        }, ct);
    }
}
