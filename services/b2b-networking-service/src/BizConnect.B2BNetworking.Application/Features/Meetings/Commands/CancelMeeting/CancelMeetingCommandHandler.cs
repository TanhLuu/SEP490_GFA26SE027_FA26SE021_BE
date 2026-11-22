using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Meetings.Commands.CancelMeeting;

public sealed class CancelMeetingCommandHandler(MeetingActions m) : IRequestHandler<CancelMeetingCommand, MeetingView>
{
    public Task<MeetingView> Handle(CancelMeetingCommand r, CancellationToken ct) => m.EndAsync(r.CompanyId, r.MeetingId, r.ExpectedVersion, false, ct);
}
