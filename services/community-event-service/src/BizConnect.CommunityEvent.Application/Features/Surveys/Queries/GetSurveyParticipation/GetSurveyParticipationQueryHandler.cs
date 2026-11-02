using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.ResolveSurveyReader;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Queries.GetSurveyParticipation;
public sealed class GetSurveyParticipationQueryHandler(ISender sender, ISurveyStore repository, TimeProvider clock, ICurrentActor actor) : IRequestHandler<GetSurveyParticipationQuery, SurveyParticipationDto>
{
    public async Task<SurveyParticipationDto> Handle(GetSurveyParticipationQuery message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        SurveyWorkflowRules.EnsureParticipant(actor, tenantId);
        var survey = await repository.FindAsync(tenantId, id, ct) ?? throw new NotFoundException();
        if (survey.Status is SurveyStatus.DRAFT or SurveyStatus.CANCELLED)
            throw new NotFoundException();
        var reader = await sender.Send(new ResolveSurveyReaderQuery(tenantId), ct);
        if (!SurveyWorkflowRules.Matches(survey, reader))
            throw new ForbiddenException();
        var submitted = await repository.HasParticipatedAsync(id, reader.CompanyId!.Value, ct);
        if (!submitted && !SurveyRules.AcceptsResponses(survey, clock.GetUtcNow()))
            throw new NotFoundException();
        return new(survey.SurveyId, survey.Title, survey.Description, survey.AnonymousResponse, survey.OpensAt, survey.ClosesAt, submitted ? [] : SurveyDto.Questionnaire(survey), submitted);
    }
}
