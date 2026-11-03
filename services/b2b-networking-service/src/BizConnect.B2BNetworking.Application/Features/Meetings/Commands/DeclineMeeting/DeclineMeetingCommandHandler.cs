using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Meetings.Commands.DeclineMeeting;

public sealed class DeclineMeetingCommandHandler(MeetingActions m) : IRequestHandler<DeclineMeetingCommand, MeetingView>
{
    public Task<MeetingView> Handle(DeclineMeetingCommand r, CancellationToken ct) => m.RespondAsync(r.CompanyId, r.MeetingId, false, ct);
}
