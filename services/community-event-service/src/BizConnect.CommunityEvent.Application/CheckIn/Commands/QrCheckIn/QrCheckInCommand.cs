using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Events;
using MediatR;

namespace BizConnect.CommunityEvent.Application.CheckIn.Commands.QrCheckIn;

public sealed record QrCheckInCommand(Guid Tenant, Guid EventId, QrRequest Request) : IRequest<CheckInReceipt>
{
    public override string ToString() => "QrCheckInCommand { Request = [REDACTED] }";
}

public sealed class QrCheckInCommandHandler(
    IEventRepository events,
    ICheckInRepository repository,
    CheckInAccess access,
    TimeProvider clock,
    AttendanceRecorder recorder) : IRequestHandler<QrCheckInCommand, CheckInReceipt>
{
    public async Task<CheckInReceipt> Handle(QrCheckInCommand message, CancellationToken ct)
    {
        var tenant = message.Tenant;
        var eventId = message.EventId;
        var request = message.Request;
        var staff = access.IsStaff(tenant);
        if (!staff) access.Participant(tenant);
        var hash = CheckInSecrets.Hash(request.Token);
        return await events.WithLockedAsync(tenant, eventId, async e =>
        {
            var token = await repository.TokenAsync(hash, ct);
            if (token is null || !token.IsValid(clock.GetUtcNow())) throw new ForbiddenException();
            var r = await events.RegistrationByIdAsync(eventId, token.RegistrationId, ct);
            if (r is null) throw new ForbiddenException();
            if (!staff) access.Own(r);
            return await recorder.RecordAsync(e, r, "QR", null, clock.GetUtcNow(), ct);
        }, ct);
    }
}
