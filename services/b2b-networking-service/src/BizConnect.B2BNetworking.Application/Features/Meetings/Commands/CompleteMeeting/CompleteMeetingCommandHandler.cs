using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Meetings.Commands.CompleteMeeting;

public sealed class CompleteMeetingCommandHandler(MeetingActions m) : IRequestHandler<CompleteMeetingCommand, MeetingView>
{
    public Task<MeetingView> Handle(CompleteMeetingCommand r, CancellationToken ct) => m.EndAsync(r.CompanyId, r.MeetingId, r.ExpectedVersion, true, ct);
}
