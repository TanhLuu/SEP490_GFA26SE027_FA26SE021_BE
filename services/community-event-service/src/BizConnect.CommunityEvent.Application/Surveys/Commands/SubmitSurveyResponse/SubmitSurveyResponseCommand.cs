using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Surveys;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Surveys.Commands.SubmitSurveyResponse;

public sealed record SubmitSurveyResponseCommand(Guid TenantId, Guid Id, SurveySubmitRequest Request) : IRequest<SurveySubmissionReceipt>;

public sealed class SubmitSurveyResponseCommandHandler(
    ISurveyRepository repository, SurveyAccess participantAccess, TimeProvider clock) : IRequestHandler<SubmitSurveyResponseCommand, SurveySubmissionReceipt>
{
    public async Task<SurveySubmissionReceipt> Handle(SubmitSurveyResponseCommand message, CancellationToken ct)
    {
        var tenantId = message.TenantId;
        var id = message.Id;
        var request = message.Request;
        participantAccess.EnsureParticipant(tenantId);
        var preview = await repository.FindAsync(tenantId, id, ct) ?? throw new NotFoundException();
        if (preview.Status is "DRAFT" or "CANCELLED") throw new NotFoundException();
        if (!preview.AcceptsResponses(clock.GetUtcNow())) throw new SurveyStateException();
        var reader = await participantAccess.ResolveAsync(tenantId, ct);
        return await repository.WithLockedAsync(tenantId, id, survey =>
        {
            if (survey.Status is "DRAFT" or "CANCELLED") throw new NotFoundException();
            if (!survey.AcceptsResponses(clock.GetUtcNow())) throw new SurveyStateException();
            if (!SurveyAccess.Matches(survey, reader)) throw new ForbiddenException();
            var response = SurveyResponse.Submit(survey, reader.AccountId, reader.CompanyId!.Value, request.Answers, clock.GetUtcNow());
            repository.AddResponse(response);
            // No respondent identity is copied to receipts, logs, metadata or outbox.
            return Task.FromResult(new SurveySubmissionReceipt(response.ResponseId, response.SubmittedAt));
        }, ct);
    }
}
