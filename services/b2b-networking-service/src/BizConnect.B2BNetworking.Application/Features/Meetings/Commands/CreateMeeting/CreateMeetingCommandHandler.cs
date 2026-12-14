using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.MembershipBenefits;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Meetings.Commands.CreateMeeting;

/// <summary>Proposes a meeting from a conversation: the proposer and the counterpart company's representative are invited;
/// the app does not choose participants.</summary>
public sealed class CreateMeetingCommandHandler(IMeetingStore repository, IMeetingUnitOfWork uow, ICurrentActor actor, IClock clock,
    MemberBenefitGate benefits, MeetingActions meetings, ICompanyRepresentativeDirectory representatives) : IRequestHandler<CreateMeetingCommand, MeetingView>
{
    public Task<MeetingView> Handle(CreateMeetingCommand r, CancellationToken ct) => MeetingExecution.RunAsync(async () =>
    {
        var account = NetworkingExecution.Owner(actor, r.CompanyId);
        if (r.ClientRequestId == Guid.Empty) throw new RequestFailure(400, "INVALID_MEETING_REQUEST_ID");
        // The original request survives changes to the meeting time.
        var requestHash = r.ClientRequestId is null ? null : Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(r)));
        async Task<MeetingView?> ReplayAsync()
        {
            if (r.ClientRequestId is not { } key) return null;
            var prior = await repository.ByRequestAsync(account, key, ct);
            if (prior is null) return null;
            if (prior.RequestHash != requestHash) throw new RequestFailure(409, "MEETING_REQUEST_CONFLICT");
            return MeetingView.From(prior);
        }
        if (await ReplayAsync() is { } existing) return existing;
        var connection = await meetings.RequireConnectionAsync(r.CompanyId, r.ConnectionId, true, ct);
        // Validate and verify every identity before opening the write transaction.
        var meeting = MeetingRules.Create(r.ConnectionId, account, r.Title, r.Description, r.MeetingType,
            r.LocationText, r.MeetingUrl, r.StartsAt, r.EndsAt, clock.UtcNow);
        meeting.ClientRequestId = r.ClientRequestId;
        meeting.RequestHash = requestHash;
        var counterpart = connection.CompanyAId == r.CompanyId ? connection.CompanyBId : connection.CompanyAId;
        var invited = (await representatives.GetAsync(counterpart, ct))
            .Where(x => x.AccountId != account).Select(x => new ParticipantIdentity(counterpart, x.AccountId)).Distinct().ToList();
        if (invited.Count == 0) throw new RequestFailure(409, "MEETING_COUNTERPART_REPRESENTATIVE_REQUIRED");
        var identities = new List<ParticipantIdentity> { new(r.CompanyId, account) };
        identities.AddRange(invited);
        foreach (var identity in identities) await meetings.VerifyAsync(identity, connection, ct);
        var contexts = await repository.TenantContextsAsync(r.ConnectionId, ct);
        var tenant = r.TenantId ?? (contexts.Count == 1 ? contexts[0] : throw new RequestFailure(400, "MEMBERSHIP_BENEFIT_TENANT_REQUIRED"));
        if (!contexts.Contains(tenant)) throw new RequestFailure(403, "MEETING_TENANT_CONTEXT_REQUIRED");
        meeting.TenantId = tenant;
        var reservation = Features.MembershipBenefits.MemberBenefitGate.Reservation(tenant, r.CompanyId, "B2B_MEETING_REQUEST",
            "meeting:" + meeting.MeetingId.ToString("N"), meeting.MeetingId.ToString("N"));
        try
        {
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
        }
        catch (RequestFailure) when (r.ClientRequestId.HasValue)
        {
            // Concurrent retries reserve independently. The gate releases only the losing reservation.
            if (await ReplayAsync() is { } winner) return winner;
            throw;
        }
    });
}
