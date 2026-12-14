using BizConnect.B2BNetworking.Application.Common;
using MediatR;
using System.Text.Json;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Application.Features.Networking;

namespace BizConnect.B2BNetworking.Application.Features.Meetings;

/// <summary>Steps the meeting use cases share: responding, ending, loading and verifying, and the history and events they record.</summary>
public sealed class MeetingActions(IMeetingStore repository, IMeetingUnitOfWork uow, IMeetingParticipantVerifier verifier,
    ICurrentActor actor, IClock clock, IOutboxStore outbox, MembershipBenefits.MemberBenefitGate? benefits = null)
{
    /// <summary>An invitee accepts. Not taking part is cancelling while the own answer is still pending: a decline.</summary>
    public Task<MeetingView> AcceptAsync(Guid company, Guid id, long version, CancellationToken ct) => MeetingExecution.RunAsync(async () =>
    {
        var account = NetworkingExecution.Owner(actor, company);
        return await uow.ExecuteAsync(async token =>
        {
            var meeting = await RequireMeetingAsync(company, id, token);
            meeting.RequireVersion(version);
            meeting.RequireActive();
            if (meeting.StartsAt <= clock.UtcNow) throw new RequestFailure(409, "MEETING_RESPONSE_WINDOW_ENDED");
            var participants = await repository.ParticipantsAsync(id, token);
            var own = participants.SingleOrDefault(x => x.AccountId == account && x.CompanyId == company)
                ?? throw new RequestFailure(403, "MEETING_OWN_PARTICIPANT_REQUIRED");
            var connection = await RequireConnectionAsync(company, meeting.ConnectionId, true, token);
            own.Respond(account, true, clock.UtcNow);
            if (meeting.ConfirmIfReady(participants, CompanyPairRules.Create(connection.CompanyAId, connection.CompanyBId)))
                await RecordAsync(meeting, "CONFIRMED", "Meeting confirmed", account, token);
            return MeetingView.From(meeting);
        }, ct);
    });
    public Task<MeetingView> EndAsync(Guid company, Guid id, long version, bool complete, CancellationToken ct) => MeetingExecution.RunAsync(async () =>
    {
        var account = NetworkingExecution.Owner(actor, company);
        (Guid Tenant, Guid Company)? refund = null;
        var view = await uow.ExecuteAsync(async token =>
        {
            var meeting = await RequireMeetingAsync(company, id, token);
            var declined = false; refund = null;
            if (complete)
            {
                if (!(await repository.ParticipantsAsync(id, token)).Any(x => x.AccountId == account && x.CompanyId == company))
                    throw new RequestFailure(403, "MEETING_OWN_PARTICIPANT_REQUIRED");
                meeting.Complete(version, clock.UtcNow);
            }
            else
            {
                if (meeting.StartsAt <= clock.UtcNow) throw new RequestFailure(409, "MEETING_ALREADY_STARTED");
                var participants = await repository.ParticipantsAsync(id, token);
                // Saying no to a proposal still awaiting this company's answer is a decline; the proposer's company gets its
                // meeting allowance back. Withdrawing one's own proposal is a cancellation and keeps it used.
                declined = meeting.Status == MeetingStatus.PROPOSED && participants.Any(x => x.AccountId == account &&
                    x.CompanyId == company && x.ResponseStatus == MeetingResponseStatus.PENDING);
                var proposer = participants.FirstOrDefault(x => x.AccountId == meeting.CreatedByAccountId)?.CompanyId;
                if (declined && proposer is { } owner && owner != company && meeting.TenantId is { } tenant) refund = (tenant, owner);
                meeting.Cancel(version);
            }
            await RecordAsync(meeting, complete ? "COMPLETED" : declined ? "DECLINED" : "CANCELLED",
                complete ? "Meeting completed" : declined ? "Meeting declined" : "Meeting cancelled", account, token);
            return MeetingView.From(meeting);
        }, ct);
        if (refund is { } back && benefits is not null)
            await benefits.ReleaseEventuallyAsync(MembershipBenefits.MemberBenefitGate.Reservation(back.Tenant, back.Company, "B2B_MEETING_REQUEST",
                "meeting-declined:" + id.ToString("N"), id.ToString("N")), CancellationToken.None);
        return view;
    });
    public async Task CancelUpcomingAsync(Guid connectionId, DateTimeOffset now, CancellationToken ct)
    {
        foreach (var meeting in await repository.UpcomingAsync(connectionId, now, ct))
        {
            meeting.Cancel(meeting.Version);
            await RecordAsync(meeting, "CANCELLED", "Meeting cancelled automatically", null, ct);
        }
    }

    public async Task VerifyAsync(ParticipantIdentity identity, Connection connection, CancellationToken ct)
    {
        MeetingPolicy.RequireParticipantCompany(identity, connection);
        if (!await verifier.RepresentsAsync(identity.AccountId, identity.CompanyId, ct))
            throw new RequestFailure(400, "MEETING_PARTICIPANT_ACCOUNT_NOT_VERIFIED");
    }
    public async Task<Connection> RequireConnectionAsync(Guid company, Guid id, bool connected, CancellationToken ct)
    {
        var connection = await repository.ConnectionAsync(company, id, ct) ?? throw new RequestFailure(connected ? 403 : 404, connected ? "MEETING_CONNECTION_PARTICIPANT_REQUIRED" : "CONNECTION_NOT_FOUND");
        if (connected) MeetingPolicy.AuthorizeCreation(actor, company, connection);
        return connection;
    }
    public async Task<Meeting> RequireMeetingAsync(Guid company, Guid id, CancellationToken ct) =>
        await repository.GetAsync(company, id, ct) ?? throw new RequestFailure(404, "MEETING_NOT_FOUND");
    public async Task RecordAsync(Meeting meeting, string type, string details, Guid? account, CancellationToken ct)
    {
        var now = clock.UtcNow;
        repository.Add(MeetingHistoryRules.Record(meeting.MeetingId, type, details, account, now));
        await outbox.AddAsync(new OutboxMessage
        {
            EventId = Guid.NewGuid(),
            EventType = type switch
            {
                "CREATED" => "BizConnect.B2BNetworking.MeetingProposed.v1",
                "CONFIRMED" => "BizConnect.B2BNetworking.MeetingConfirmed.v1",
                "RESCHEDULED" => "BizConnect.B2BNetworking.MeetingRescheduled.v1",
                "CANCELLED" => "BizConnect.B2BNetworking.MeetingCancelled.v1",
                "DECLINED" => "BizConnect.B2BNetworking.MeetingDeclined.v1",
                _ => "BizConnect.B2BNetworking.MeetingCompleted.v1"
            },
            AggregateType = "Meeting",
            AggregateId = meeting.MeetingId,
            PayloadVersion = 1,
            Payload = JsonSerializer.Serialize(new MeetingChangedV1(meeting.MeetingId, meeting.ConnectionId, meeting.Status.ToString(),
                meeting.Version, meeting.StartsAt, meeting.EndsAt)),
            OccurredAt = now
        }, ct);
    }
}
