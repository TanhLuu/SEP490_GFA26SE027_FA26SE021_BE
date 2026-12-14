using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Meetings.Commands.AcceptMeeting;

public sealed class AcceptMeetingCommandHandler(MeetingActions m) : IRequestHandler<AcceptMeetingCommand, MeetingView>
{
    public Task<MeetingView> Handle(AcceptMeetingCommand r, CancellationToken ct) => m.AcceptAsync(r.CompanyId, r.MeetingId, r.ExpectedVersion, ct);
}
