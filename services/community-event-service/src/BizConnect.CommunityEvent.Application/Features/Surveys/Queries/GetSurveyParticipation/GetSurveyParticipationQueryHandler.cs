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
        if (survey.Status is SurveyStatus.DRAFT)
            throw new NotFoundException();
        var reader = await sender.Send(new ResolveSurveyReaderQuery(tenantId), ct);
        if (!SurveyWorkflowRules.Matches(survey, reader))
            throw new ForbiddenException(SurveyCodes.NotInAudience);
        var companyId = reader.CompanyId!.Value;
        var now = clock.GetUtcNow();
        var status = SurveyRules.DisplayStatus(survey, now);
        var submitted = await repository.HasParticipatedAsync(id, companyId, ct);
        // A cancelled survey shows only that it was cancelled: no questions, no answers read back.
        if (survey.Status == SurveyStatus.CANCELLED)
            return new(survey.SurveyId, survey.Title, survey.Description, survey.AnonymousResponse, survey.OpensAt, survey.ClosesAt, [], submitted, status, CancellationReason: survey.CancellationReason);
        // Closed or not yet open (MSG46): reported by status, not as missing, and without the questionnaire.
        if (!submitted && !SurveyRules.AcceptsResponses(survey, now))
            return new(survey.SurveyId, survey.Title, survey.Description, survey.AnonymousResponse, survey.OpensAt, survey.ClosesAt, [], false, status);
        if (!submitted)
            return new(survey.SurveyId, survey.Title, survey.Description, survey.AnonymousResponse, survey.OpensAt, survey.ClosesAt, SurveyDto.Questionnaire(survey), false, status);
        // The company reads back its own answers; anonymous answers are not linked to it.
        var own = survey.AnonymousResponse ? null : await repository.FindCompanyResponseAsync(id, companyId, ct);
        return new(survey.SurveyId, survey.Title, survey.Description, survey.AnonymousResponse, survey.OpensAt, survey.ClosesAt, own is null ? [] : SurveyDto.Questionnaire(survey), true, status, own?.SubmittedAt, own?.Answers);
    }
}
