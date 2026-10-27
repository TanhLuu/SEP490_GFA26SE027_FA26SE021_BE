using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Surveys.Queries.GetSurveyParticipation;

public sealed record GetSurveyParticipationQuery(Guid TenantId, Guid Id) : IRequest<SurveyParticipationDto>;

public sealed class GetSurveyParticipationQueryHandler(
    ISurveyRepository repository, SurveyAccess participantAccess, TimeProvider clock) : IRequestHandler<GetSurveyParticipationQuery, SurveyParticipationDto>
{
    public async Task<SurveyParticipationDto> Handle(GetSurveyParticipationQuery message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        participantAccess.EnsureParticipant(tenantId);
        var survey = await repository.FindAsync(tenantId, id, ct) ?? throw new NotFoundException();
        if (survey.Status is SurveyStatus.DRAFT or SurveyStatus.CANCELLED) throw new NotFoundException();
        var reader = await participantAccess.ResolveAsync(tenantId, ct);
        if (!SurveyAccess.Matches(survey, reader)) throw new ForbiddenException();
        var submitted = await repository.HasParticipatedAsync(id, reader.CompanyId!.Value, ct);
        if (!submitted && !survey.AcceptsResponses(clock.GetUtcNow())) throw new NotFoundException();
        return new(survey.SurveyId, survey.Title, survey.Description, survey.AnonymousResponse,
            survey.OpensAt, survey.ClosesAt, submitted ? [] : SurveyDto.Questionnaire(survey), submitted);
    }
}
