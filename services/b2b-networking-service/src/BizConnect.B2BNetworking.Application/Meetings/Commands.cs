using MediatR;
using System.Text.Json;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Application.Networking;
namespace BizConnect.B2BNetworking.Application.Meetings;

public sealed record CreateMeetingCommand(Guid CompanyId, Guid ConnectionId, string Title, string? Description, string MeetingType,
    string? LocationText, string? MeetingUrl, DateTimeOffset StartsAt, DateTimeOffset EndsAt,
    IReadOnlyList<ParticipantIdentity>? InvitedParticipants, Guid? TenantId = null) : IRequest<MeetingView>;
public sealed record AcceptMeetingCommand(Guid CompanyId, Guid MeetingId) : IRequest<MeetingView>;
public sealed record DeclineMeetingCommand(Guid CompanyId, Guid MeetingId) : IRequest<MeetingView>;
public sealed record RescheduleMeetingCommand(Guid CompanyId, Guid MeetingId, long ExpectedVersion, DateTimeOffset StartsAt, DateTimeOffset EndsAt) : IRequest<MeetingView>;
public sealed record CancelMeetingCommand(Guid CompanyId, Guid MeetingId, long ExpectedVersion) : IRequest<MeetingView>;
public sealed record CompleteMeetingCommand(Guid CompanyId, Guid MeetingId, long ExpectedVersion) : IRequest<MeetingView>;
public sealed record AddMeetingParticipantCommand(Guid CompanyId, Guid MeetingId, Guid ParticipantCompanyId, Guid AccountId) : IRequest<MeetingView>;

public sealed class MeetingMutations(IMeetingRepository repository, IMeetingUnitOfWork uow, IMeetingParticipantVerifier verifier,
    ICurrentActor actor, IClock clock, IOutboxRepository outbox, MembershipBenefits.MemberBenefitGate benefits)
{
    public Task<MeetingView> CreateAsync(CreateMeetingCommand r, CancellationToken ct) => MeetingExecution.RunAsync(async () =>
    {
        var account = NetworkingExecution.Owner(actor, r.CompanyId);
        var connection = await RequireConnectionAsync(r.CompanyId, r.ConnectionId, true, ct);
        // Validate and verify every identity before opening the write transaction.
        var meeting = Meeting.Create(r.ConnectionId, account, r.Title, r.Description, r.MeetingType,
            r.LocationText, r.MeetingUrl, r.StartsAt, r.EndsAt, clock.UtcNow);
        var identities = new List<ParticipantIdentity> { new(r.CompanyId, account) };
        if (r.InvitedParticipants is null || r.InvitedParticipants.Count is < 1 or > 99)
            throw new RequestFailure(400, "INVALID_MEETING_PARTICIPANT_COUNT");
        identities.AddRange(r.InvitedParticipants);
        if (identities.Any(x => x is null || x.CompanyId == Guid.Empty || x.AccountId == Guid.Empty) ||
            identities.Select(x => x.AccountId).Distinct().Count() != identities.Count)
            throw new RequestFailure(400, "INVALID_OR_DUPLICATE_MEETING_PARTICIPANT");
        if (!identities.Any(x => x.CompanyId == connection.CompanyAId) || !identities.Any(x => x.CompanyId == connection.CompanyBId))
            throw new RequestFailure(400, "MEETING_BOTH_COMPANIES_REQUIRED");
        foreach (var identity in identities) await VerifyAsync(identity, connection, ct);
        var contexts = await repository.TenantContextsAsync(r.ConnectionId, ct);
        var tenant = r.TenantId ?? (contexts.Count == 1 ? contexts[0] : throw new RequestFailure(400, "MEMBERSHIP_BENEFIT_TENANT_REQUIRED"));
        if (!contexts.Contains(tenant)) throw new RequestFailure(403, "MEETING_TENANT_CONTEXT_REQUIRED");
        var reservation = MembershipBenefits.MemberBenefitGate.Reservation(tenant, r.CompanyId, "B2B_MEETING_REQUEST",
            "meeting:" + meeting.MeetingId.ToString("N"), meeting.MeetingId.ToString("N"));
        return await benefits.ExecuteAsync([reservation], () => uow.ExecuteAsync(async token =>
        {
            await RequireConnectionAsync(r.CompanyId, r.ConnectionId, true, token);
            MeetingRules.Schedule(meeting.MeetingType, meeting.LocationText, meeting.MeetingUrl, meeting.StartsAt, meeting.EndsAt, clock.UtcNow);
            repository.Add(meeting);
            foreach (var identity in identities)
                repository.Add(MeetingParticipant.Invite(meeting.MeetingId, identity.CompanyId, identity.AccountId,
                    identity.AccountId == account ? meeting.CreatedAt : null));
            await RecordAsync(meeting, "CREATED", "Meeting created", account, token);
            return MeetingView.From(meeting);
        }, ct), ct);
    });
    public Task<MeetingView> RespondAsync(Guid company, Guid id, bool accept, CancellationToken ct) => MeetingExecution.RunAsync(async () =>
    {
        var account = NetworkingExecution.Owner(actor, company);
        return await uow.ExecuteAsync(async token =>
        {
            var meeting = await RequireMeetingAsync(company, id, token); meeting.RequireActive();
            if (meeting.StartsAt <= clock.UtcNow) throw new RequestFailure(409, "MEETING_RESPONSE_WINDOW_ENDED");
            var participants = await repository.ParticipantsAsync(id, token);
            var own = participants.SingleOrDefault(x => x.AccountId == account && x.CompanyId == company)
                ?? throw new RequestFailure(403, "MEETING_OWN_PARTICIPANT_REQUIRED");
            own.Respond(account, accept, clock.UtcNow);
            var connection = await RequireConnectionAsync(company, meeting.ConnectionId, false, token);
            if (accept && meeting.ConfirmIfReady(participants, CompanyPair.Create(connection.CompanyAId, connection.CompanyBId)))
                await RecordAsync(meeting, "CONFIRMED", "Meeting confirmed", account, token);
            if (!accept)
            {
                meeting.Cancel(meeting.Version);
                await RecordAsync(meeting, "DECLINED", "Đối tác từ chối lời mời tham gia lịch hẹn", account, token);
            }
            return MeetingView.From(meeting);
        }, ct);
    });
    public Task<MeetingView> RescheduleAsync(RescheduleMeetingCommand r, CancellationToken ct) => MeetingExecution.RunAsync(async () =>
    {
        var account = NetworkingExecution.Owner(actor, r.CompanyId);
        return await uow.ExecuteAsync(async token =>
        {
            var meeting = await RequireMeetingAsync(r.CompanyId, r.MeetingId, token);
            var participants = await repository.ParticipantsAsync(r.MeetingId, token);
            if (!participants.Any(x => x.AccountId == account && x.CompanyId == r.CompanyId))
                throw new RequestFailure(403, "MEETING_OWN_PARTICIPANT_REQUIRED");
            var oldStart = meeting.StartsAt; var oldEnd = meeting.EndsAt;
            meeting.Reschedule(account, r.ExpectedVersion, r.StartsAt, r.EndsAt, clock.UtcNow,
                participants);
            await RecordAsync(meeting, "RESCHEDULED",
                $"Schedule changed from {oldStart:O}/{oldEnd:O} to {meeting.StartsAt:O}/{meeting.EndsAt:O}", account, token);
            return MeetingView.From(meeting);
        }, ct);
    });
    public Task<MeetingView> EndAsync(Guid company, Guid id, long version, bool complete, CancellationToken ct) => MeetingExecution.RunAsync(async () =>
    {
        var account = NetworkingExecution.Owner(actor, company);
        return await uow.ExecuteAsync(async token =>
        {
            var meeting = await RequireMeetingAsync(company, id, token);
            if (complete)
            {
                if (!(await repository.ParticipantsAsync(id, token)).Any(x => x.AccountId == account && x.CompanyId == company))
                    throw new RequestFailure(403, "MEETING_OWN_PARTICIPANT_REQUIRED");
                meeting.Complete(version, clock.UtcNow);
            }
            else meeting.Cancel(version);
            await RecordAsync(meeting, complete ? "COMPLETED" : "CANCELLED", complete ? "Meeting completed" : "Meeting cancelled", account, token);
            return MeetingView.From(meeting);
        }, ct);
    });
    public Task<MeetingView> AddParticipantAsync(AddMeetingParticipantCommand r, CancellationToken ct) => MeetingExecution.RunAsync(async () =>
    {
        var account = NetworkingExecution.Owner(actor, r.CompanyId);
        // Use a read DTO here so external verification cannot leave a stale tracked meeting.
        var detail = await repository.DetailAsync(r.CompanyId, r.MeetingId, ct) ?? throw new RequestFailure(404, "MEETING_NOT_FOUND");
        if (detail.Meeting.CreatedByAccountId != account) throw new RequestFailure(403, "MEETING_CREATOR_REQUIRED");
        RequireAddable(Enum.Parse<MeetingStatus>(detail.Meeting.Status), detail.Meeting.StartsAt);
        var connection = await RequireConnectionAsync(r.CompanyId, detail.Meeting.ConnectionId, false, ct);
        await VerifyAsync(new(r.ParticipantCompanyId, r.AccountId), connection, ct);
        return await uow.ExecuteAsync(async token =>
        {
            var meeting = await RequireMeetingAsync(r.CompanyId, r.MeetingId, token);
            if (meeting.CreatedByAccountId != account) throw new RequestFailure(403, "MEETING_CREATOR_REQUIRED");
            RequireAddable(meeting.Status, meeting.StartsAt);
            var freshConnection = await RequireConnectionAsync(r.CompanyId, meeting.ConnectionId, false, token);
            MeetingPolicy.RequireParticipantCompany(new(r.ParticipantCompanyId, r.AccountId), freshConnection);
            var participants = await repository.ParticipantsAsync(r.MeetingId, token);
            if (participants.Any(x => x.AccountId == r.AccountId)) throw new RequestFailure(409, "MEETING_PARTICIPANT_CONFLICT");
            if (participants.Count >= 100) throw new RequestFailure(409, "MEETING_PARTICIPANT_LIMIT");
            repository.Add(MeetingParticipant.Invite(r.MeetingId, r.ParticipantCompanyId, r.AccountId));
            return MeetingView.From(meeting);
        }, ct);
    });
    private void RequireAddable(MeetingStatus status, DateTimeOffset start)
    {
        if (status != MeetingStatus.PROPOSED || start <= clock.UtcNow) throw new RequestFailure(409, "MEETING_PARTICIPANT_ADD_NOT_ALLOWED");
    }
    private async Task VerifyAsync(ParticipantIdentity identity, Connection connection, CancellationToken ct)
    {
        MeetingPolicy.RequireParticipantCompany(identity, connection);
        if (!await verifier.RepresentsAsync(identity.AccountId, identity.CompanyId, ct))
            throw new RequestFailure(400, "MEETING_PARTICIPANT_ACCOUNT_NOT_VERIFIED");
    }
    private async Task<Connection> RequireConnectionAsync(Guid company, Guid id, bool connected, CancellationToken ct)
    {
        var connection = await repository.ConnectionAsync(company, id, ct) ?? throw new RequestFailure(connected ? 403 : 404, connected ? "MEETING_CONNECTION_PARTICIPANT_REQUIRED" : "CONNECTION_NOT_FOUND");
        if (connected) MeetingPolicy.AuthorizeCreation(actor, company, connection);
        return connection;
    }
    private async Task<Meeting> RequireMeetingAsync(Guid company, Guid id, CancellationToken ct) =>
        await repository.GetAsync(company, id, ct) ?? throw new RequestFailure(404, "MEETING_NOT_FOUND");
    private async Task RecordAsync(Meeting meeting, string type, string details, Guid account, CancellationToken ct)
    {
        var now = clock.UtcNow;
        repository.Add(MeetingHistory.Record(meeting.MeetingId, type, details, account, now));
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
