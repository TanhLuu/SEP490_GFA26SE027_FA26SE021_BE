using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.MembershipBenefits;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Meetings.Commands.CreateMeeting;

/// <summary>Proposes a meeting on a connection; every participant must represent one of its two companies.</summary>
public sealed class CreateMeetingCommandHandler(IMeetingStore repository, IMeetingUnitOfWork uow, ICurrentActor actor, IClock clock,
    MemberBenefitGate benefits, MeetingActions meetings) : IRequestHandler<CreateMeetingCommand, MeetingView>
{
    public Task<MeetingView> Handle(CreateMeetingCommand r, CancellationToken ct) => MeetingExecution.RunAsync(async () =>
    {
        var account = NetworkingExecution.Owner(actor, r.CompanyId);
        var connection = await meetings.RequireConnectionAsync(r.CompanyId, r.ConnectionId, true, ct);
        // Validate and verify every identity before opening the write transaction.
        var meeting = MeetingRules.Create(r.ConnectionId, account, r.Title, r.Description, r.MeetingType,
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
        foreach (var identity in identities) await meetings.VerifyAsync(identity, connection, ct);
        var contexts = await repository.TenantContextsAsync(r.ConnectionId, ct);
        var tenant = r.TenantId ?? (contexts.Count == 1 ? contexts[0] : throw new RequestFailure(400, "MEMBERSHIP_BENEFIT_TENANT_REQUIRED"));
        if (!contexts.Contains(tenant)) throw new RequestFailure(403, "MEETING_TENANT_CONTEXT_REQUIRED");
        var reservation = Features.MembershipBenefits.MemberBenefitGate.Reservation(tenant, r.CompanyId, "B2B_MEETING_REQUEST",
            "meeting:" + meeting.MeetingId.ToString("N"), meeting.MeetingId.ToString("N"));
        return await benefits.ExecuteAsync([reservation], () => uow.ExecuteAsync(async token =>
        {
            await meetings.RequireConnectionAsync(r.CompanyId, r.ConnectionId, true, token);
            MeetingScheduleRules.Schedule(meeting.MeetingType, meeting.LocationText, meeting.MeetingUrl, meeting.StartsAt, meeting.EndsAt, clock.UtcNow);
            repository.Add(meeting);
            foreach (var identity in identities)
                repository.Add(MeetingParticipantRules.Invite(meeting.MeetingId, identity.CompanyId, identity.AccountId,
                    identity.AccountId == account ? meeting.CreatedAt : null));
            await meetings.RecordAsync(meeting, "CREATED", "Meeting created", account, token);
            return MeetingView.From(meeting);
        }, ct), ct);
    });
}
