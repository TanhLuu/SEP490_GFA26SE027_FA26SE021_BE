using MediatR;
using System.Text.Json;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Application.Networking;
namespace BizConnect.B2BNetworking.Application.Outcomes;

public sealed record ReportConnectionOutcomeCommand(Guid CompanyId, Guid ConnectionId, string OutcomeType, string? Summary = null) : IRequest<OutcomeView>;
public sealed record RespondToOutcomeCommand(Guid CompanyId, Guid OutcomeId, string Status, string? Comment = null) : IRequest<OutcomeConfirmationView>;
public sealed class ReportConnectionOutcomeHandler(IOutcomeRepository repository, IOutcomeUnitOfWork uow,
    ICurrentActor actor, IClock clock, IOutboxRepository outbox) : IRequestHandler<ReportConnectionOutcomeCommand, OutcomeView>
{
    public Task<OutcomeView> Handle(ReportConnectionOutcomeCommand r, CancellationToken ct) => OutcomeExecution.RunAsync(async () =>
    {
        NetworkingExecution.Owner(actor, r.CompanyId);
        return await uow.ExecuteAsync(async token =>
        {
            var connection = await repository.ConnectionAsync(r.CompanyId, r.ConnectionId, token) ?? throw new RequestFailure(404, "CONNECTION_NOT_FOUND");
            OutcomeAccess.RequireParticipant(actor, r.CompanyId, connection); OutcomeAccess.RequireReportable(connection);
            var outcome = ConnectionOutcome.Report(connection.ConnectionId, actor.CompanyId!.Value, r.OutcomeType, r.Summary, clock.UtcNow);
            repository.Add(outcome);
            await outbox.AddAsync(new OutboxMessage
            {
                EventId = Guid.NewGuid(),
                EventType = "BizConnect.B2BNetworking.ConnectionOutcomeReported.v1",
                AggregateType = "ConnectionOutcome",
                AggregateId = outcome.ConnectionOutcomeId,
                PayloadVersion = 1,
                Payload = JsonSerializer.Serialize(new OutcomeReportedV1(outcome.ConnectionOutcomeId, outcome.ConnectionId,
                    outcome.ReportedByCompanyId, outcome.OutcomeType, outcome.ReportedAt)),
                OccurredAt = outcome.ReportedAt
            }, token);
            return new OutcomeView(outcome.ConnectionOutcomeId, outcome.ConnectionId, outcome.ReportedByCompanyId, outcome.OutcomeType,
                outcome.Summary, outcome.ReportedAt, [], null, false);
        }, ct);
    });
}
public sealed class RespondToOutcomeHandler(IOutcomeRepository repository, IOutcomeUnitOfWork uow,
    ICurrentActor actor, IClock clock, IOutboxRepository outbox) : IRequestHandler<RespondToOutcomeCommand, OutcomeConfirmationView>
{
    public Task<OutcomeConfirmationView> Handle(RespondToOutcomeCommand r, CancellationToken ct) => OutcomeExecution.RunAsync(async () =>
    {
        NetworkingExecution.Owner(actor, r.CompanyId);
        return await uow.ExecuteAsync(async token =>
        {
            var outcome = await repository.GetAsync(r.CompanyId, r.OutcomeId, token) ?? throw new RequestFailure(404, "OUTCOME_NOT_FOUND");
            if (await repository.HasResponseAsync(r.OutcomeId, r.CompanyId, token)) throw new RequestFailure(409, "OUTCOME_CONFIRMATION_CONFLICT");
            var response = OutcomeConfirmation.Respond(outcome.ConnectionOutcomeId, actor.CompanyId!.Value, r.Status, r.Comment, clock.UtcNow);
            repository.Add(response);
            await outbox.AddAsync(new OutboxMessage
            {
                EventId = Guid.NewGuid(),
                EventType = "BizConnect.B2BNetworking.OutcomeConfirmationRecorded.v1",
                AggregateType = "ConnectionOutcome",
                AggregateId = outcome.ConnectionOutcomeId,
                PayloadVersion = 1,
                Payload = JsonSerializer.Serialize(new OutcomeResponseV1(response.OutcomeConfirmationId, response.ConnectionOutcomeId,
                    response.CompanyId, response.Status, response.ConfirmedAt)),
                OccurredAt = response.ConfirmedAt
            }, token);
            return OutcomeConfirmationView.From(response);
        }, ct);
    });
}

