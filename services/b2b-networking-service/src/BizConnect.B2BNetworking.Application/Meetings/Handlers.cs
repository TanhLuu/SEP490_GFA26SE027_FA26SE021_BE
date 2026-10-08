using MediatR;
namespace BizConnect.B2BNetworking.Application.Meetings;

public sealed class CreateMeetingHandler(MeetingMutations m) : IRequestHandler<CreateMeetingCommand, MeetingView>
{
    public Task<MeetingView> Handle(CreateMeetingCommand r, CancellationToken ct) => m.CreateAsync(r, ct);
}
public sealed class AcceptMeetingHandler(MeetingMutations m) : IRequestHandler<AcceptMeetingCommand, MeetingView>
{
    public Task<MeetingView> Handle(AcceptMeetingCommand r, CancellationToken ct) => m.RespondAsync(r.CompanyId, r.MeetingId, true, ct);
}
public sealed class DeclineMeetingHandler(MeetingMutations m) : IRequestHandler<DeclineMeetingCommand, MeetingView>
{
    public Task<MeetingView> Handle(DeclineMeetingCommand r, CancellationToken ct) => m.RespondAsync(r.CompanyId, r.MeetingId, false, ct);
}
public sealed class RescheduleMeetingHandler(MeetingMutations m) : IRequestHandler<RescheduleMeetingCommand, MeetingView>
{
    public Task<MeetingView> Handle(RescheduleMeetingCommand r, CancellationToken ct) => m.RescheduleAsync(r, ct);
}
public sealed class CancelMeetingHandler(MeetingMutations m) : IRequestHandler<CancelMeetingCommand, MeetingView>
{
    public Task<MeetingView> Handle(CancelMeetingCommand r, CancellationToken ct) => m.EndAsync(r.CompanyId, r.MeetingId, r.ExpectedVersion, false, ct);
}
public sealed class CompleteMeetingHandler(MeetingMutations m) : IRequestHandler<CompleteMeetingCommand, MeetingView>
{
    public Task<MeetingView> Handle(CompleteMeetingCommand r, CancellationToken ct) => m.EndAsync(r.CompanyId, r.MeetingId, r.ExpectedVersion, true, ct);
}
public sealed class AddMeetingParticipantHandler(MeetingMutations m) : IRequestHandler<AddMeetingParticipantCommand, MeetingView>
{
    public Task<MeetingView> Handle(AddMeetingParticipantCommand r, CancellationToken ct) => m.AddParticipantAsync(r, ct);
}

