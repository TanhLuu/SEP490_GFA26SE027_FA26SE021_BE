using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Surveys.Queries.ResolveSurveyReader;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Surveys;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Surveys.Commands.SubmitSurveyResponse;
public sealed class SubmitSurveyResponseCommandHandler(ISender sender, ISurveyStore repository, TimeProvider clock, ICurrentActor actor) : IRequestHandler<SubmitSurveyResponseCommand, SurveySubmissionReceipt>
{
    public async Task<SurveySubmissionReceipt> Handle(SubmitSurveyResponseCommand message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        var request = message.Request;
        SurveyWorkflowRules.EnsureParticipant(actor, tenantId);
        var preview = await repository.FindAsync(tenantId, id, ct) ?? throw new NotFoundException();
        if (preview.Status is SurveyStatus.DRAFT or SurveyStatus.CANCELLED)
            throw new NotFoundException();
        var reader = await sender.Send(new ResolveSurveyReaderQuery(tenantId), ct);
        return await WithSurveyLockAsync(tenantId, id, async survey =>
        {
            if (survey.Status is SurveyStatus.DRAFT or SurveyStatus.CANCELLED)
                throw new NotFoundException();
            if (!SurveyWorkflowRules.Matches(survey, reader))
                throw new ForbiddenException(SurveyCodes.NotInAudience);
            if (await repository.HasParticipatedAsync(id, reader.CompanyId!.Value, ct))
                return new SurveySubmissionReceipt(null, null, true);
            if (!SurveyRules.AcceptsResponses(survey, clock.GetUtcNow()))
                throw new SurveyStateException();
            var response = SurveyResponseRules.Submit(survey, reader.AccountId, reader.CompanyId!.Value, request.Answers, clock.GetUtcNow());
            repository.AddParticipation(SurveyParticipationRules.Record(id, reader.CompanyId!.Value));
            repository.AddResponse(response);
            // No respondent identity is copied to receipts, logs, metadata or outbox.
            return new SurveySubmissionReceipt(response.ResponseId, response.SubmittedAt);
        }, ct);
    }

    private Task<T> WithSurveyLockAsync<T>(Guid tenant, Guid id, Func<BizConnect.CommunityEvent.Domain.Surveys.Survey, Task<T>> work, CancellationToken ct) => repository.WithLockedAsync(tenant, id, survey => work(survey ?? throw new NotFoundException()), ct);
}
