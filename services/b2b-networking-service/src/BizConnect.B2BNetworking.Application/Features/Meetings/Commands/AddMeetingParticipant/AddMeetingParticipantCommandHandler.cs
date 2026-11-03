using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.MembershipBenefits;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Meetings.Commands.AddMeetingParticipant;

/// <summary>The creator invites another representative of either company before the meeting starts.</summary>
public sealed class AddMeetingParticipantCommandHandler(IMeetingStore repository, IMeetingUnitOfWork uow, ICurrentActor actor, IClock clock,
    MemberBenefitGate benefits, MeetingActions meetings) : IRequestHandler<AddMeetingParticipantCommand, MeetingView>
{
    public Task<MeetingView> Handle(AddMeetingParticipantCommand r, CancellationToken ct) => MeetingExecution.RunAsync(async () =>
    {
        var account = NetworkingExecution.Owner(actor, r.CompanyId);
        // Use a read DTO here so external verification cannot leave a stale tracked meeting.
        var detail = await repository.DetailAsync(r.CompanyId, r.MeetingId, ct) ?? throw new RequestFailure(404, "MEETING_NOT_FOUND");
        if (detail.Meeting.CreatedByAccountId != account) throw new RequestFailure(403, "MEETING_CREATOR_REQUIRED");
        meetings.RequireAddable(Enum.Parse<MeetingStatus>(detail.Meeting.Status), detail.Meeting.StartsAt);
        var connection = await meetings.RequireConnectionAsync(r.CompanyId, detail.Meeting.ConnectionId, false, ct);
        await meetings.VerifyAsync(new(r.ParticipantCompanyId, r.AccountId), connection, ct);
        return await uow.ExecuteAsync(async token =>
        {
            var meeting = await meetings.RequireMeetingAsync(r.CompanyId, r.MeetingId, token);
            if (meeting.CreatedByAccountId != account) throw new RequestFailure(403, "MEETING_CREATOR_REQUIRED");
            meetings.RequireAddable(meeting.Status, meeting.StartsAt);
            var freshConnection = await meetings.RequireConnectionAsync(r.CompanyId, meeting.ConnectionId, false, token);
            MeetingPolicy.RequireParticipantCompany(new(r.ParticipantCompanyId, r.AccountId), freshConnection);
            var participants = await repository.ParticipantsAsync(r.MeetingId, token);
            if (participants.Any(x => x.AccountId == r.AccountId)) throw new RequestFailure(409, "MEETING_PARTICIPANT_CONFLICT");
            if (participants.Count >= 100) throw new RequestFailure(409, "MEETING_PARTICIPANT_LIMIT");
            repository.Add(MeetingParticipantRules.Invite(r.MeetingId, r.ParticipantCompanyId, r.AccountId));
            return MeetingView.From(meeting);
        }, ct);
    });
}
