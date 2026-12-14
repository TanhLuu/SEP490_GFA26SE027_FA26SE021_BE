using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.MembershipBenefits;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Domain.Rules;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Meetings.Commands.RescheduleMeeting;

/// <summary>A participant moves the meeting; the others must accept the new time again.</summary>
public sealed class RescheduleMeetingCommandHandler(IMeetingStore repository, IMeetingUnitOfWork uow, ICurrentActor actor, IClock clock,
    MeetingActions meetings) : IRequestHandler<RescheduleMeetingCommand, MeetingView>
{
    public Task<MeetingView> Handle(RescheduleMeetingCommand r, CancellationToken ct) => MeetingExecution.RunAsync(async () =>
    {
        var account = NetworkingExecution.Owner(actor, r.CompanyId);
        return await uow.ExecuteAsync(async token =>
        {
            var meeting = await meetings.RequireMeetingAsync(r.CompanyId, r.MeetingId, token);
            await meetings.RequireConnectionAsync(r.CompanyId, meeting.ConnectionId, true, token);
            var participants = await repository.ParticipantsAsync(r.MeetingId, token);
            if (!participants.Any(x => x.AccountId == account && x.CompanyId == r.CompanyId))
                throw new RequestFailure(403, "MEETING_OWN_PARTICIPANT_REQUIRED");
            var oldStart = meeting.StartsAt; var oldEnd = meeting.EndsAt;
            meeting.Reschedule(account, r.ExpectedVersion, r.StartsAt, r.EndsAt, clock.UtcNow,
                participants);
            await meetings.RecordAsync(meeting, "RESCHEDULED",
                $"Schedule changed from {oldStart:O}/{oldEnd:O} to {meeting.StartsAt:O}/{meeting.EndsAt:O}", account, token);
            return MeetingView.From(meeting);
        }, ct);
    });
}
