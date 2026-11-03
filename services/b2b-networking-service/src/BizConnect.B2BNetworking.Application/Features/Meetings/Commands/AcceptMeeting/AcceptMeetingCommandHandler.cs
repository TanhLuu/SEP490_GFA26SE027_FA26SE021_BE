using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Meetings.Commands.AcceptMeeting;

public sealed class AcceptMeetingCommandHandler(MeetingActions m) : IRequestHandler<AcceptMeetingCommand, MeetingView>
{
    public Task<MeetingView> Handle(AcceptMeetingCommand r, CancellationToken ct) => m.RespondAsync(r.CompanyId, r.MeetingId, true, ct);
}
